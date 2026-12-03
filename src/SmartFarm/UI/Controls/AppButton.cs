using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;
namespace SmartFarm.UI.Controls;

public enum ButtonKind { Primary, Secondary, Danger }
public class AppButton : Button
{
    private ButtonKind kind;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonKind Kind { get => kind; set { kind = value; ApplyStyle(); } }

    public AppButton()
    {
        Height = 40; Width = 140; Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 1;
        Font = AppFonts.Body; Kind = ButtonKind.Primary;
        MouseEnter += (_, _) => { if (Enabled && Kind == ButtonKind.Primary) BackColor = AppColors.PrimaryHover; };
        MouseLeave += (_, _) => ApplyStyle();
        EnabledChanged += (_, _) => ApplyStyle();
    }
    private void ApplyStyle()
    {
        BackColor = !Enabled ? AppColors.Border : kind == ButtonKind.Primary ? AppColors.Primary : kind == ButtonKind.Danger ? AppColors.Error : AppColors.Card;
        ForeColor = !Enabled ? AppColors.TextMuted : kind == ButtonKind.Secondary ? AppColors.TextSecondary : Color.White;
        FlatAppearance.BorderColor = kind == ButtonKind.Secondary ? AppColors.Border : BackColor;
    }
}