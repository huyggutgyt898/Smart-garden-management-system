using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.IoT.Views;

public partial class IoTDashboardView : UserControl
{
    private IoTDashboardForm? embeddedForm;

    public IoTDashboardView()
    {
        bool designMode = LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        if (!designMode)
            FeaturePage.Demand(Permission.ViewIoT);

        InitializeComponent();

        if (designMode)
            return;

        embeddedForm = new IoTDashboardForm
        {
            TopLevel = false,
            FormBorderStyle = FormBorderStyle.None,
            MinimumSize = Size.Empty,
            Dock = DockStyle.Fill
        };
        Controls.Add(embeddedForm);
        VisibleChanged += (_, _) => embeddedForm?.SetPageActive(Visible);
        Disposed += (_, _) =>
        {
            IoTDashboardForm? form = embeddedForm;
            embeddedForm = null;
            if (form is not null && !form.IsDisposed)
            {
                form.Close();
                form.Dispose();
            }
        };
        embeddedForm.Show();
    }
}
