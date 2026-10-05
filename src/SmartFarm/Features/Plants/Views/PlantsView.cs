using System.Windows.Forms;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.Plants.Views;

public partial class PlantsView : UserControl
{
    public PlantsView()
    {
        InitializeComponent();
        var page = ViewLayout.Page(this, "Cây trồng", "Danh mục cây trồng và lịch sử canh tác theo ô đất");
        var catalog = new Panel { Dock = DockStyle.Fill };
        var catalogRow = ViewLayout.Columns(59, 41);
        var typeForm = ViewLayout.Form(("Tên cây", new AppTextBox()), ("Mô tả", new AppTextBox()),
            ("Thời gian thu hoạch", new AppTextBox()), ("Ghi chú", new AppTextBox()));
        var typeCard = ViewLayout.Card("Thông tin loại cây", typeForm);
        typeCard.Controls.Add(ViewLayout.Actions(ViewLayout.PendingAction("Lưu thông tin")));
        ViewLayout.Cells(catalogRow,
            ViewLayout.Card("Danh mục loại cây", ViewLayout.Grid("Tên cây", "Mô tả", "Thời gian thu hoạch")),
            typeCard);
        catalog.Controls.Add(catalogRow);

        var planted = new Panel { Dock = DockStyle.Fill, Visible = false };
        var plantedRow = ViewLayout.Columns(59, 41);
        var plantingForm = ViewLayout.Form(("Ô đất", ViewLayout.Select("Chọn ô đất")),
            ("Loại cây", ViewLayout.Select("Chọn loại cây")), ("Ngày trồng", new AppTextBox { PlaceholderText = "Chưa chọn ngày" }),
            ("Tình trạng sinh trưởng", ViewLayout.Select("Chọn tình trạng")), ("Ghi chú", new AppTextBox()));
        var plantingCard = ViewLayout.Card("Ghi nhận cây trồng", plantingForm);
        plantingCard.Controls.Add(ViewLayout.Actions(ViewLayout.PendingAction("Lưu thông tin")));
        ViewLayout.Cells(plantedRow,
            ViewLayout.Card("Cây trồng theo ô đất", ViewLayout.Grid("Ô đất", "Cây trồng", "Ngày trồng", "Trạng thái")),
            plantingCard);
        planted.Controls.Add(plantedRow);

        ViewLayout.Add(page, ViewLayout.Tabs(i => { catalog.Visible = i == 0; planted.Visible = i == 1; },
            "Danh mục cây", "Cây theo ô đất"), 59);
        var host = new Panel { Dock = DockStyle.Fill };
        host.Controls.Add(planted);
        host.Controls.Add(catalog);
        ViewLayout.Add(page, host, 530);
    }
}
