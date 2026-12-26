using System.Windows.Forms;

namespace SmartFarm.UI.Controls;

public sealed class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}
