/*
  ============================================================
  SMARTGARDEN - ĐIỀU KHIỂN NHÀ KÍNH MINI (Arduino Uno R3)
  ============================================================

  CHỨC NĂNG
    - Đọc: nhiệt độ + độ ẩm không khí (DHT11), độ ẩm đất, ánh sáng (sáng/tối)
    - Tự động: đất khô -> bật bơm tưới; trời tối -> bật đèn
    - Báo động: còi + LED đỏ khi có sự cố; bình thường LED xanh sáng
    - Nhận lệnh từ máy tính (WinForms) qua cổng USB để điều khiển từ xa

  THƯ VIỆN CẦN CÀI (Sketch > Include Library > Manage Libraries)
    - "DHT sensor library" của Adafruit
    - "Adafruit Unified Sensor"

  SƠ ĐỒ CHÂN (khớp với hướng dẫn nối mạch)
    D2  = DHT11 (DATA)          A0  = Cảm biến độ ẩm đất (AO)
    D3  = Cảm biến ánh sáng (DO)
    D4  = Relay (IN) -> bơm
    D5  = Còi            D6 = LED đỏ       D7 = LED xanh lá
    D9, D10, D11 = LED RGB (đèn quang hợp) - KHÔNG BẮT BUỘC

  GIAO TIẾP USB (Serial 9600 baud)
    Arduino gửi mỗi 2 giây một JSON object trên một dòng; giá trị cảm biến
    không đọc được gửi là null. WinForms ghi các giá trị này vào Supabase.
    Máy tính gửi lệnh ASCII (kết thúc bằng xuống dòng):
      PUMP_ON/OFF, LED_GREEN_ON/OFF, LED_RED_ON/OFF, BUZZ_ON/OFF,
      LAMP_ON/OFF, AUTO_ON/OFF, RAW
*/

#include <DHT.h>
#include <string.h>

// ============================================================
// 1. KHAI BÁO CHÂN
// ============================================================
const byte PIN_DHT       = 2;    // DHT11
const byte PIN_LIGHT     = 3;    // cảm biến ánh sáng, chân DO (số)
const byte PIN_RELAY     = 4;    // relay điều khiển bơm
const byte PIN_BUZZER    = 5;    // còi
const byte PIN_LED_RED   = 6;    // LED đỏ: báo lỗi
const byte PIN_LED_GREEN = 7;    // LED xanh: hoạt động bình thường
const byte PIN_RGB_R     = 9;    // LED RGB - kênh đỏ
const byte PIN_RGB_G     = 10;   // LED RGB - kênh xanh lá
const byte PIN_RGB_B     = 11;   // LED RGB - kênh xanh dương
const byte PIN_SOIL      = A0;   // độ ẩm đất, chân AO (tương tự)

// ============================================================
// 2. CẤU HÌNH - CHỈNH Ở ĐÂY CHO KHỚP LINH KIỆN
// ============================================================
#define DHTTYPE DHT11                  // dùng DHT22 (màu trắng) thì đổi thành DHT22

const bool USE_RGB_LAMP        = false;// mạch hiện chưa lắp LED RGB; lắp rồi thì đổi thành true
const bool RELAY_ACTIVE_LOW    = true; // true: relay kích mức THẤP (đa số module).
                                       // Nếu bơm chạy ngược (đứng yên lại chạy) -> đổi false
const bool LIGHT_DARK_IS_HIGH  = true; // true: DO = HIGH nghĩa là TỐI.
                                       // Nếu sáng/tối bị ngược -> đổi false
const bool RGB_COMMON_ANODE    = false;// LED RGB chân chung nối 5V thì đổi true

// Hiệu chỉnh cảm biến đất: gửi lệnh RAW trong Serial Monitor để đọc số thô
const int SOIL_DRY = 850;              // số thô khi đầu dò để ngoài không khí (khô)
const int SOIL_WET = 380;              // số thô khi nhúng nước (ướt)

// Ngưỡng điều khiển
const int   SOIL_LOW  = 35;            // độ ẩm đất dưới mức này (%) -> tưới
const float TEMP_MAX  = 38.0;          // nhiệt độ trên mức này (°C) -> báo động

// Thời gian (mili giây)
const unsigned long AUTO_PUMP_MS   = 3000;   // mỗi đợt tưới tự động chạy 3 giây
const unsigned long AUTO_REST_MS   = 30000;  // nghỉ 30 giây cho nước thấm rồi mới đo lại
const unsigned long MANUAL_MAX_MS  = 15000;  // bơm bật tay tự tắt sau 15 giây (chống tràn)
const unsigned long READ_EVERY_MS  = 2000;   // chu kỳ đọc cảm biến + gửi dữ liệu

// Tưới tự động quá 5 đợt mà đất vẫn khô -> nghi hết nước/hỏng bơm: dừng và báo lỗi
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
bool lampOn = false;             // trạng thái đèn
bool autoMode = true;            // true = tự động, false = điều khiển tay
bool alarmOn = false;            // có sự cố
bool muted = false;              // đã tắt còi (đèn đỏ vẫn sáng)
bool manualGreenEnabled = false;
bool manualGreenOn = false;
bool manualRedEnabled = false;
bool manualRedOn = false;
bool buzzerOutput = false;
bool ledGreenOutput = false;
bool ledRedOutput = false;

unsigned long pumpStart = 0;     // lúc bơm bắt đầu chạy
unsigned long pumpStop = 0;      // lúc bơm dừng lần gần nhất (0 = chưa chạy)
unsigned long pumpLimit = 0;     // bơm chạy tối đa bao lâu thì tự tắt
unsigned long lastRead = 0;      // lần đọc cảm biến gần nhất
byte autoCycles = 0;             // số đợt tưới tự động liên tiếp

char cmd[16];                    // bộ đệm nhận lệnh từ máy tính
byte cmdLen = 0;

// ============================================================
// 4. HÀM ĐIỀU KHIỂN THIẾT BỊ
// ============================================================

// Bật/tắt bơm. limitMs = thời gian chạy tối đa, hết giờ loop() sẽ tự tắt.
void setPump(bool on, unsigned long limitMs = 0) {
  // Relay kích mức thấp: bật bơm = LOW. Biểu thức dưới xử lý cả 2 loại relay.
  digitalWrite(PIN_RELAY, (on != RELAY_ACTIVE_LOW) ? HIGH : LOW);
  if (on) {
    pumpStart = millis();
    pumpLimit = limitMs;
  } else if (pumpOn) {
    pumpStop = millis();         // ghi lại lúc tắt để tính thời gian nghỉ
  }
  pumpOn = on;
}

// Bật/tắt đèn quang hợp (LED RGB phát đỏ + xanh dương = màu tím, hợp cho cây)
void setLamp(bool on) {
  lampOn = on;
  if (!USE_RGB_LAMP) return;
  digitalWrite(PIN_RGB_R, (on != RGB_COMMON_ANODE) ? HIGH : LOW);
  digitalWrite(PIN_RGB_G, RGB_COMMON_ANODE ? HIGH : LOW);   // kênh xanh lá luôn tắt
  digitalWrite(PIN_RGB_B, (on != RGB_COMMON_ANODE) ? HIGH : LOW);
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
  // Điều kiện báo động: đọc DHT lỗi, cảm biến đất lỗi, quá nóng, hoặc tưới nhiều mà đất không ẩm
  alarmOn = isnan(temp) || isnan(hum) || soilFault
            || temp > TEMP_MAX
            || autoCycles >= AUTO_MAX_CYCLES;

  if (!alarmOn) muted = false;               // hết sự cố thì lần sau còi kêu lại được
  if (soilPct >= SOIL_LOW) autoCycles = 0;   // đất đã đủ ẩm -> xóa bộ đếm

  if (!autoMode) return;                     // đang điều khiển tay: bỏ qua phần tự động

  setLamp(isDark);                           // tối thì bật đèn, sáng thì tắt

  // Tưới khi: bơm đang tắt + cảm biến tốt + đất khô + đã nghỉ đủ lâu + chưa quá số đợt
  bool rested = (pumpStop == 0) || (millis() - pumpStop >= AUTO_REST_MS);
  if (!pumpOn && !soilFault && soilPct < SOIL_LOW && rested && autoCycles < AUTO_MAX_CYCLES) {
    setPump(true, AUTO_PUMP_MS);
    autoCycles++;
  }
}

// ============================================================
// 7. GIAO TIẾP VỚI MÁY TÍNH
// ============================================================

// Gửi một JSON object trên mỗi dòng để WinForms lưu trực tiếp vào Supabase.
void sendData() {
  bool dhtFault = isnan(temp) || isnan(hum);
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
  Serial.print(F(",\"lamp\":")); Serial.print(lampOn ? F("true") : F("false"));
  Serial.print(F(",\"auto\":")); Serial.print(autoMode ? F("true") : F("false"));
  Serial.print(F(",\"error\":"));
  Serial.print((dhtFault || soilFault || autoCycles >= AUTO_MAX_CYCLES) ? F("true") : F("false"));
  Serial.println('}');
}

// Xử lý 1 lệnh nhận được. Phản hồi "OK,<lệnh>" hoặc "ERR,<lệnh>".
void handleCommand(const char *c) {
  if      (!strcmp(c, "PUMP_ON"))  { autoMode = false; setPump(true, MANUAL_MAX_MS); }
  else if (!strcmp(c, "PUMP_OFF")) { autoMode = false; setPump(false); }
  else if (!strcmp(c, "LAMP_ON"))  { autoMode = false; setLamp(true); }
  else if (!strcmp(c, "LAMP_OFF")) { autoMode = false; setLamp(false); }
  else if (!strcmp(c, "LED_GREEN_ON"))  { manualGreenEnabled = true; manualGreenOn = true; }
  else if (!strcmp(c, "LED_GREEN_OFF")) { manualGreenEnabled = true; manualGreenOn = false; }
  else if (!strcmp(c, "LED_RED_ON"))    { manualRedEnabled = true; manualRedOn = true; }
  else if (!strcmp(c, "LED_RED_OFF"))   { manualRedEnabled = true; manualRedOn = false; }
  else if (!strcmp(c, "BUZZ_ON"))  { muted = false; }
  else if (!strcmp(c, "BUZZ_OFF")) { muted = true; }
  else if (!strcmp(c, "AUTO_ON"))  { autoMode = true; autoCycles = 0; }
  else if (!strcmp(c, "AUTO_OFF")) { autoMode = false; setPump(false); }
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
  digitalWrite(PIN_LED_GREEN, ledGreenOutput);
}

// ============================================================
// 9. CHƯƠNG TRÌNH CHÍNH
// ============================================================
void setup() {
  // Đặt mức "tắt" cho relay TRƯỚC khi bật chế độ OUTPUT,
  // để bơm không bị giật chạy một nhịp lúc cấp điện
  digitalWrite(PIN_RELAY, RELAY_ACTIVE_LOW ? HIGH : LOW);
  pinMode(PIN_RELAY, OUTPUT);

  pinMode(PIN_BUZZER, OUTPUT);
  pinMode(PIN_LED_RED, OUTPUT);
  pinMode(PIN_LED_GREEN, OUTPUT);
  pinMode(PIN_RGB_R, OUTPUT);
  pinMode(PIN_RGB_G, OUTPUT);
  pinMode(PIN_RGB_B, OUTPUT);
  pinMode(PIN_LIGHT, INPUT);
  setLamp(false);

  Serial.begin(9600);
  dht.begin();
  delay(2000);                    // DHT11 cần ~2 giây để ổn định
  readSensors();
}

void loop() {
  readSerial();                   // luôn kiểm tra lệnh từ máy tính

  // An toàn: bơm chạy quá thời gian cho phép thì tự tắt
  if (pumpOn && millis() - pumpStart >= pumpLimit) setPump(false);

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