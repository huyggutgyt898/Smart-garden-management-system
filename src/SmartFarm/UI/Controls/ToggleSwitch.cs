using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class ToggleSwitch : CheckBox
{
    public ToggleSwitch() { Appearance = Appearance.Button; FlatStyle = FlatStyle.Flat; Width = 92; Height = 36; TextAlign = ContentAlignment.MiddleCenter; CheckedChanged += (_, _) => RefreshState(); RefreshState(); }
    private void RefreshState() { Text = Checked ? "Bật" : "Tắt"; BackColor = Checked ? AppColors.Primary : AppColors.Highlight; ForeColor = Checked ? Color.White : AppColors.TextSecondary; FlatAppearance.BorderColor = Checked ? AppColors.Primary : AppColors.Border; }
}
