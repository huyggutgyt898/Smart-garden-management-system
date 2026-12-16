/*
  ============================================================
  SMARTGARDEN - ĐIỀU KHIỂN NHÀ KÍNH MINI (Arduino Uno R3)
  ============================================================

  CHỨC NĂNG
    - Đọc: nhiệt độ + độ ẩm không khí (DHT11), độ ẩm đất, ánh sáng (sáng/tối)
    - Tự động: kiểm tra ngưỡng tưới mỗi phút; nhiệt độ vượt ngưỡng trên HOẶC
      đất dưới ngưỡng dưới -> bơm 10 giây, nghỉ 1 phút rồi kiểm tra lại
    - Đèn quang hợp: tối (0) -> bật, sáng -> tắt; điều khiển tay được đến
      khi cảm biến đổi trạng thái sáng/tối
    - Báo động: còi + LED đỏ khi có sự cố
    - Đèn quang hợp ở D7: tối thì bật, sáng thì tắt, độc lập cảnh báo
    - Nhận lệnh từ máy tính (WinForms) qua cổng USB để điều khiển từ xa

  THƯ VIỆN CẦN CÀI (Sketch > Include Library > Manage Libraries)
    - "DHT sensor library" của Adafruit
    - "Adafruit Unified Sensor"

  SƠ ĐỒ CHÂN (khớp với hướng dẫn nối mạch)
    D2  = DHT11 (DATA)          A0  = Cảm biến độ ẩm đất (AO)
    D3  = Cảm biến ánh sáng (DO)
    D4  = Relay (IN) -> bơm
    D5  = Còi            D6 = LED đỏ       D7 = Đèn quang hợp

  GIAO TIẾP USB (Serial 9600 baud)
    Arduino gửi mỗi 2 giây một JSON object trên một dòng; giá trị cảm biến
    không đọc được gửi là null. WinForms ghi các giá trị này vào Supabase.
    Máy tính gửi lệnh ASCII (kết thúc bằng xuống dòng):
      PUMP_ON/OFF, PUMP_RULE,<temp_max>,<soil_min>, PUMP_RULE_OFF,
      LED_GREEN_ON/OFF, LED_RED_ON/OFF, BUZZ_ON/OFF, LAMP_ON/OFF,
      ALARM_ON/OFF, AUTO_ON/OFF, RAW
*/

#include <DHT.h>
#include <math.h>
#include <string.h>
#include <stdlib.h>

// ============================================================
// 1. KHAI BÁO CHÂN
// ============================================================
const byte PIN_DHT       = 2;    // DHT11
const byte PIN_LIGHT     = 3;    // cảm biến ánh sáng, chân DO (số)
const byte PIN_RELAY     = 4;    // relay điều khiển bơm
const byte PIN_BUZZER    = 5;    // còi
const byte PIN_LED_RED   = 6;    // LED đỏ: báo lỗi
const byte PIN_LAMP      = 7;    // đèn quang hợp: bật khi tối, độc lập cảnh báo
const byte PIN_SOIL      = A0;   // độ ẩm đất, chân AO (tương tự)

// ============================================================
// 2. CẤU HÌNH - CHỈNH Ở ĐÂY CHO KHỚP LINH KIỆN
// ============================================================
#define DHTTYPE DHT11                  // dùng DHT22 (màu trắng) thì đổi thành DHT22

const bool RELAY_ACTIVE_LOW    = false;// Đang dùng COM-NO; mức tắt mặc định là LOW.
                                       // Nếu module kích LOW thì đổi true và kiểm tra relay khi ngắt tải.
const bool LIGHT_DARK_IS_HIGH  = true; // true: DO = HIGH nghĩa là TỐI.
                                       // Nếu sáng/tối bị ngược -> đổi false
const bool LAMP_ACTIVE_LOW     = false;// D7 mặc định bật ở HIGH; đổi true nếu mạch driver kích LOW

// Hiệu chỉnh cảm biến đất: gửi lệnh RAW trong Serial Monitor để đọc số thô
const int SOIL_DRY = 850;              // số thô khi đầu dò để ngoài không khí (khô)
const int SOIL_WET = 380;              // số thô khi nhúng nước (ướt)

// Ngưỡng tưới được WinForms gửi từ Supabase; chưa nhận đủ ngưỡng thì bơm tự động tắt.
// Thời gian (mili giây)
const unsigned long AUTO_PUMP_MS   = 10000;  // mỗi đợt tưới tự động chạy 10 giây
const unsigned long AUTO_REST_MS   = 60000;  // nghỉ 1 phút sau mỗi đợt tưới
const unsigned long AUTO_CHECK_MS  = 60000;  // kiểm tra điều kiện tưới mỗi phút
const unsigned long READ_EVERY_MS  = 2000;   // chu kỳ đọc cảm biến + gửi dữ liệu

// Không tưới vô hạn nếu điều kiện không được cải thiện sau nhiều chu kỳ.
const byte AUTO_MAX_CYCLES = 5;

// ============================================================
// 3. BIẾN TOÀN CỤC
// ============================================================
DHT dht(PIN_DHT, DHTTYPE);

float temp = NAN, hum = NAN;     // nhiệt độ, độ ẩm không khí (NAN = đọc lỗi)
int   soilPct   = 0;             // độ ẩm đất 0-100 %
bool  soilFault = false;         // cảm biến đất lỗi (mất nguồn/chạm mạch)
bool  isDark    = false;         // true = trời tối

bool pumpOn = false;             // trạng thái bơm
bool pumpAutomatic = false;      // phân biệt chu kỳ bơm tự động với bật tay
bool lampOn = false;             // trạng thái đèn
bool lampManualOverride = false;
bool lampSensorInitialized = false;
bool lastLampSensorDark = false;
bool autoMode = true;            // true = tự động, false = điều khiển tay
bool alarmOn = false;            // có sự cố
bool computerAlarmOn = false;    // cảnh báo ngưỡng do WinForms tính từ dữ liệu Supabase
bool muted = false;              // đã tắt còi (đèn đỏ vẫn sáng)
bool manualGreenEnabled = false;
bool manualGreenOn = false;
bool manualRedEnabled = false;
bool manualRedOn = false;
bool buzzerOutput = false;
bool ledGreenOutput = false;
bool ledRedOutput = false;
bool pumpRuleConfigured = false;
float pumpTemperatureMaximum = NAN;
float pumpSoilMoistureMinimum = NAN;

unsigned long pumpStart = 0;     // lúc bơm bắt đầu chạy
unsigned long pumpStop = 0;      // lúc bơm dừng lần gần nhất (0 = chưa chạy)
unsigned long pumpLimit = 0;     // bơm chạy tối đa bao lâu thì tự tắt
unsigned long lastRead = 0;      // lần đọc cảm biến gần nhất
unsigned long lastAutoPumpCheck = 0;
byte autoCycles = 0;             // số đợt tưới tự động liên tiếp

char cmd[48];                    // đủ chỗ cho lệnh ngưỡng tưới có số thập phân
byte cmdLen = 0;

// ============================================================
// 4. HÀM ĐIỀU KHIỂN THIẾT BỊ
// ============================================================

// limitMs = 0 giữ bơm bật đến khi có lệnh tắt; giá trị khác 0 đặt thời hạn tự tắt.
void setPump(bool on, unsigned long limitMs = 0, bool automatic = false) {
  // Biểu thức dưới xử lý cả relay kích mức thấp và kích mức cao.
  digitalWrite(PIN_RELAY, (on != RELAY_ACTIVE_LOW) ? HIGH : LOW);
  if (on) {
    pumpStart = millis();
    pumpLimit = limitMs;
  } else if (pumpOn) {
    pumpStop = millis();         // ghi lại lúc tắt để tính thời gian nghỉ
    if (pumpAutomatic)
      lastAutoPumpCheck = pumpStop;
  }
  pumpOn = on;
  pumpAutomatic = on && automatic;
}

// Đèn quang hợp dùng D7; điều khiển riêng với LED cảnh báo.
void setLamp(bool on) {
  lampOn = on;
  digitalWrite(PIN_LAMP, (on != LAMP_ACTIVE_LOW) ? HIGH : LOW);
}

bool configurePumpRule(const char *values) {
  char *temperatureEnd = nullptr;
  double temperatureMaximum = strtod(values, &temperatureEnd);
  if (temperatureEnd == values || *temperatureEnd != ',') return false;

  const char *soilStart = temperatureEnd + 1;
  char *soilEnd = nullptr;
  double soilMinimum = strtod(soilStart, &soilEnd);
  if (soilEnd == soilStart || *soilEnd != '\0') return false;
  if (isnan(temperatureMaximum) || isinf(temperatureMaximum) ||
      isnan(soilMinimum) || isinf(soilMinimum) ||
      soilMinimum < 0 || soilMinimum > 100) return false;

  pumpTemperatureMaximum = (float)temperatureMaximum;
  pumpSoilMoistureMinimum = (float)soilMinimum;
  pumpRuleConfigured = true;
  autoCycles = 0;
  lastAutoPumpCheck = 0;
  return true;
}

// ============================================================
// 5. ĐỌC CẢM BIẾN
// ============================================================
void readSensors() {
  temp = dht.readTemperature();   // trả NAN nếu đọc lỗi
  hum  = dht.readHumidity();

  // Độ ẩm đất: đổi số thô (0-1023) sang % theo 2 mốc đã hiệu chỉnh
  int raw = analogRead(PIN_SOIL);
  soilFault = (raw < 20);         // gần 0 = mất nguồn hoặc đứt dây
  soilPct = constrain(map(raw, SOIL_DRY, SOIL_WET, 0, 100), 0, 100);

  // Ánh sáng: chỉ có 2 mức sáng/tối
  bool level = digitalRead(PIN_LIGHT);
  isDark = (level == (LIGHT_DARK_IS_HIGH ? HIGH : LOW));
}

// ============================================================
// 6. LOGIC TỰ ĐỘNG + BÁO ĐỘNG
// ============================================================
void control() {
  if (!lampSensorInitialized) {
    lampSensorInitialized = true;
    lastLampSensorDark = isDark;
  } else if (isDark != lastLampSensorDark) {
    lampManualOverride = false;
    lastLampSensorDark = isDark;
  }
  if (!lampManualOverride) setLamp(isDark);

  // Ngưỡng nhiệt độ và các ngưỡng cảm biến do WinForms đọc từ Supabase.
  // Arduino giữ cảnh báo cho lỗi phần cứng và lỗi tưới.
  bool localAlarm = isnan(temp) || isnan(hum) || soilFault
                    || autoCycles >= AUTO_MAX_CYCLES;
  alarmOn = computerAlarmOn || localAlarm;

  if (!alarmOn) muted = false;               // hết sự cố thì lần sau còi kêu lại được

  if (!autoMode) return;                     // đang điều khiển tay: bỏ qua phần tự động

  unsigned long now = millis();
  if (lastAutoPumpCheck != 0 && now - lastAutoPumpCheck < AUTO_CHECK_MS)
    return;
  lastAutoPumpCheck = now;

  bool temperatureAboveThreshold = pumpRuleConfigured &&
      !isnan(temp) && temp > pumpTemperatureMaximum;
  bool soilBelowThreshold = pumpRuleConfigured &&
      !soilFault && soilPct < pumpSoilMoistureMinimum;
  bool irrigationCondition = temperatureAboveThreshold || soilBelowThreshold;
  if (pumpRuleConfigured && !irrigationCondition) autoCycles = 0;

  bool rested = (pumpStop == 0) || (millis() - pumpStop >= AUTO_REST_MS);
  if (!pumpOn && irrigationCondition && rested &&
      autoCycles < AUTO_MAX_CYCLES) {
    setPump(true, AUTO_PUMP_MS, true);
    autoCycles++;
  }
}

// ============================================================
// 7. GIAO TIẾP VỚI MÁY TÍNH
// ============================================================

// Gửi một JSON object trên mỗi dòng để WinForms lưu trực tiếp vào Supabase.
void sendData() {
  Serial.print(F("{\"soil\":"));
  if (soilFault) Serial.print(F("null")); else Serial.print(soilPct);
  Serial.print(F(",\"temperature\":"));
  if (isnan(temp)) Serial.print(F("null")); else Serial.print(temp, 1);
  Serial.print(F(",\"humidity\":"));
  if (isnan(hum)) Serial.print(F("null")); else Serial.print(hum, 1);
  Serial.print(F(",\"light\":")); Serial.print(isDark ? 0 : 1);
  Serial.print(F(",\"pump\":")); Serial.print(pumpOn ? F("true") : F("false"));
  Serial.print(F(",\"ledGreen\":")); Serial.print(ledGreenOutput ? F("true") : F("false"));
  Serial.print(F(",\"ledRed\":")); Serial.print(ledRedOutput ? F("true") : F("false"));
  Serial.print(F(",\"buzzer\":")); Serial.print(buzzerOutput ? F("true") : F("false"));
  Serial.print(F(",\"buzzerMuted\":")); Serial.print(muted ? F("true") : F("false"));
  Serial.print(F(",\"lamp\":")); Serial.print(lampOn ? F("true") : F("false"));
  Serial.print(F(",\"lampSupported\":true"));
  Serial.print(F(",\"auto\":")); Serial.print(autoMode ? F("true") : F("false"));
  Serial.print(F(",\"error\":"));
  Serial.print(alarmOn ? F("true") : F("false"));
  Serial.println('}');
}

// Xử lý 1 lệnh nhận được. Phản hồi "OK,<lệnh>" hoặc "ERR,<lệnh>".
void handleCommand(const char *c) {
  if      (!strcmp(c, "PING"))     { Serial.println(F("OK,PING")); return; }
  else if (!strcmp(c, "PUMP_ON"))  { setPump(true); }
  else if (!strcmp(c, "PUMP_OFF")) { setPump(false); }
  else if (!strcmp(c, "LAMP_ON"))  { lampManualOverride = true; setLamp(true); }
  else if (!strcmp(c, "LAMP_OFF")) { lampManualOverride = true; setLamp(false); }
  else if (!strncmp(c, "PUMP_RULE,", 10)) {
    if (!configurePumpRule(c + 10)) {
      Serial.println(F("ERR,PUMP_RULE_INVALID"));
      return;
    }
  }
  else if (!strcmp(c, "PUMP_RULE_OFF")) {
    pumpRuleConfigured = false;
    autoCycles = 0;
    if (pumpAutomatic) setPump(false);
  }
  else if (!strcmp(c, "LED_GREEN_ON"))  { manualGreenEnabled = true; manualGreenOn = true; }
  else if (!strcmp(c, "LED_GREEN_OFF")) { manualGreenEnabled = true; manualGreenOn = false; }
  else if (!strcmp(c, "LED_RED_ON"))    { manualRedEnabled = true; manualRedOn = true; }
  else if (!strcmp(c, "LED_RED_OFF"))   { manualRedEnabled = true; manualRedOn = false; }
  else if (!strcmp(c, "BUZZ_ON"))  { muted = false; }
  else if (!strcmp(c, "BUZZ_OFF")) { muted = true; }
  else if (!strcmp(c, "ALARM_ON"))  { computerAlarmOn = true; muted = false; }
  else if (!strcmp(c, "ALARM_OFF")) { computerAlarmOn = false; }
  else if (!strcmp(c, "AUTO_ON"))  {
    autoMode = true;
    autoCycles = 0;
    lastAutoPumpCheck = 0;
  }
  else if (!strcmp(c, "AUTO_OFF")) {
    autoMode = false;
    if (pumpAutomatic) setPump(false);
  }
  else if (!strcmp(c, "RAW"))      { Serial.print(F("RAW,")); Serial.println(analogRead(PIN_SOIL)); return; }
  else { Serial.print(F("ERR,")); Serial.println(c); return; }
  Serial.print(F("OK,")); Serial.println(c);
}

// Gom từng ký tự nhận được thành 1 dòng lệnh hoàn chỉnh rồi xử lý
void readSerial() {
  while (Serial.available()) {
    char ch = Serial.read();
    if (ch == '\n' || ch == '\r') {            // gặp xuống dòng = hết lệnh
      if (cmdLen > 0) {
        cmd[cmdLen] = '\0';
        handleCommand(cmd);
        cmdLen = 0;
      }
    } else if (cmdLen < sizeof(cmd) - 1) {
      cmd[cmdLen++] = ch;
    }
  }
}

// ============================================================
// 8. LED BÁO TRẠNG THÁI + CÒI
// ============================================================
void updateOutputs() {
  // Còi kêu "bíp" 0,2 giây mỗi giây khi có sự cố và chưa bị tắt tiếng.
  // Dùng còi loại active (có sẵn mạch dao động), chỉ cần cấp điện là kêu.
  bool beep = alarmOn && !muted && (millis() % 1000 < 200);
  buzzerOutput = beep;
  ledRedOutput = alarmOn || (manualRedEnabled && manualRedOn);
  ledGreenOutput = !alarmOn && (!manualGreenEnabled || manualGreenOn);
  digitalWrite(PIN_BUZZER, buzzerOutput);
  digitalWrite(PIN_LED_RED, ledRedOutput);       // cảnh báo luôn ưu tiên bật LED đỏ
}

// ============================================================
// 9. CHƯƠNG TRÌNH CHÍNH
// ============================================================
void setup() {
  // Đặt mức "tắt" cho relay TRƯỚC khi bật chế độ OUTPUT,
  // để bơm không bị giật chạy một nhịp lúc cấp điện
  digitalWrite(PIN_RELAY, RELAY_ACTIVE_LOW ? HIGH : LOW);
  pinMode(PIN_RELAY, OUTPUT);
  setPump(false);

  pinMode(PIN_BUZZER, OUTPUT);
  pinMode(PIN_LED_RED, OUTPUT);
  pinMode(PIN_LAMP, OUTPUT);
  pinMode(PIN_LIGHT, INPUT);
  setLamp(false);

  Serial.begin(9600);
  dht.begin();
  delay(2000);                    // DHT11 cần ~2 giây để ổn định
  readSensors();
}

void loop() {
  readSerial();                   // luôn kiểm tra lệnh từ máy tính

  // Chỉ tự tắt khi có thời hạn, ví dụ chu kỳ tưới tự động.
  if (pumpOn && pumpLimit > 0 && millis() - pumpStart >= pumpLimit) setPump(false);

  // Mỗi 2 giây: đọc cảm biến -> điều khiển -> gửi dữ liệu
  if (millis() - lastRead >= READ_EVERY_MS) {
    lastRead = millis();
    readSensors();
    control();
    updateOutputs();
    sendData();
  }

  updateOutputs();                // cập nhật LED và còi liên tục
}