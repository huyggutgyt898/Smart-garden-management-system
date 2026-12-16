using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

// An opaque photo pane. The PictureBox is resized to cover it at the source aspect ratio.
// Native PictureBox painting avoids transparent-parent background repaint artifacts.
public sealed class LoginBackgroundPanel : Panel
{
    private readonly PictureBox photo;

    public LoginBackgroundPanel()
    {
        BackColor = AppColors.Background;
        AutoScroll = false;
        photo = new PictureBox
        {
            Image = UiAssets.LoginBackground,
            SizeMode = PictureBoxSizeMode.StretchImage,
            BackColor = AppColors.Background
        };
        Controls.Add(photo);
        Resize += (_, _) => FitPhoto();
    }

    private void FitPhoto()
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        Image source = UiAssets.LoginBackground;
        double scale = Math.Max((double)ClientSize.Width / source.Width,
            (double)ClientSize.Height / source.Height);
        int width = (int)Math.Ceiling(source.Width * scale);
        int height = (int)Math.Ceiling(source.Height * scale);
        photo.Bounds = new Rectangle((ClientSize.Width - width) / 5,
            (ClientSize.Height - height) / 2, width, height);
    }
}
