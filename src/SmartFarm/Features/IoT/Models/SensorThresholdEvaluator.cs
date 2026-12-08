namespace SmartFarm.Features.IoT.Models;

public static class SensorThresholdEvaluator
{
    public static bool IsOutside(decimal value, decimal? minimum, decimal? maximum) =>
        (minimum is decimal lower && value < lower) ||
        (maximum is decimal upper && value > upper);
}
