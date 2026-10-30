
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;

namespace SmartFarm.Features.AI.Views;

public sealed class AiAssistantView : UserControl
{
    public AiAssistantView()
    {
        FeaturePage.Demand(Permission.UseAi);

        FeaturePage.Attach(
            this,
            "Trợ lý AI",
            "Hỗ trợ hỏi đáp và phân tích ảnh cây trồng bằng AI.",

            // ==========================
            // TAB 1: HỎI ĐÁP AI
            // ==========================
            new FeatureTab(
                "Hỏi đáp",
                new AiChatView()
            ),

            // ==========================
            // TAB 2: PHÂN TÍCH ẢNH
            // ==========================
            new FeatureTab(
                "Phân tích ảnh",
                new AiCameraView()
            )
        );
    }
}
