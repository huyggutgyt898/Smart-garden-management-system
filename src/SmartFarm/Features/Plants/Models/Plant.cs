using SmartFarm.Core.Models;

namespace SmartFarm.Features.Plants.Models;

public class Plant : ModelBase
{
    public string TenCay { get; set; } = string.Empty;
    public string? MoTa { get; set; }
}