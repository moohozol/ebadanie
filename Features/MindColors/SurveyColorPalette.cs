namespace Ebadanie.Features.MindColors;

internal static class SurveyColorPalette
{
    public static (byte Red, byte Green, byte Blue) GetBarColor(SurveyColor color) => color switch
    {
        SurveyColor.Red => (252, 158, 139),
        SurveyColor.Blue => (146, 178, 251),
        SurveyColor.Yellow => (253, 211, 125),
        SurveyColor.Green => (140, 200, 178),
        _ => throw new ArgumentOutOfRangeException(nameof(color))
    };

    public static string GetBarColorHex(SurveyColor color)
    {
        var (red, green, blue) = GetBarColor(color);
        return $"#{red:x2}{green:x2}{blue:x2}";
    }
}
