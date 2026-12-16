using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class ToggleSwitch : CheckBox
{
    private Color activeColor = AppColors.Primary;

    [Category("Appearance")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color ActiveColor
    {
        get => activeColor;
        set
        {
            activeColor = value;
            RefreshState();
        }
    }

    public ToggleSwitch() { Appearance = Appearance.Button; FlatStyle = FlatStyle.Flat; Width = 92; Height = 36; TextAlign = ContentAlignment.MiddleCenter; CheckedChanged += (_, _) => RefreshState(); RefreshState(); }
    private void RefreshState() { Text = Checked ? "Bật" : "Tắt"; BackColor = Checked ? ActiveColor : AppColors.Highlight; ForeColor = Checked ? Color.White : AppColors.TextSecondary; FlatAppearance.BorderColor = Checked ? ActiveColor : AppColors.Border; }
}
