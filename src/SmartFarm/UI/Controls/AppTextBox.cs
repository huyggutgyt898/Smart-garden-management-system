using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;
public class AppTextBox : TextBox
{
    public AppTextBox()
    {
        BorderStyle = BorderStyle.FixedSingle;
        BackColor = AppColors.Card; ForeColor = AppColors.TextPrimary;
        Font = AppFonts.Body; Height = 36;
        Enter += (_, _) => BackColor = AppColors.Highlight;
        Leave += (_, _) => BackColor = AppColors.Card;
    }
}
