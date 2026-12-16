using System;
using System.Windows.Forms;
namespace SmartFarm.UI.Controls;
public class SearchBox : UserControl
{
    public AppTextBox Input { get; } = new AppTextBox { Dock = DockStyle.Fill, PlaceholderText = "Tìm kiếm..." };
    public event EventHandler? SearchTextChanged;
    public SearchBox() { Height = 38; Controls.Add(Input); Input.TextChanged += (_, e) => SearchTextChanged?.Invoke(this, e); }
    public string SearchText => Input.Text;
}
