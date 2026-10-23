using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class AppComboBox : ComboBox
{
    public AppComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        BackColor = AppColors.Card; ForeColor = AppColors.TextPrimary;
        Font = AppFonts.Body; Height = 36; Width = 180;
    }
}
