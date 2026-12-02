namespace MobileApp.Controls;

/// <summary>
/// Typed access to the colour tokens in Resources/Styles/Colors.xaml for the
/// pages that are built in code (the buyer module and the tab bars).
/// Every lookup has a hard-coded fallback so a missing resource never throws.
/// </summary>
public static class Theme
{
    public static Color Ink => Get("Ink", "#0C2E3C");
    public static Color InkSoft => Get("InkSoft", "#4F6B75");
    public static Color InkMuted => Get("InkMuted", "#8DA2A8");
    public static Color Line => Get("Line", "#E4E9E7");
    public static Color LineStrong => Get("LineStrong", "#CFD9D7");
    public static Color Canvas => Get("Canvas", "#F5F7F5");
    public static Color Surface => Get("Surface", "#FFFFFF");
    public static Color SurfaceMuted => Get("SurfaceMuted", "#EEF2F1");
    public static Color Accent => Get("Accent", "#0E7C86");
    public static Color AccentSoft => Get("AccentSoft", "#E2F1F1");
    public static Color Navy => Get("Primary", "#0B3B54");
    public static Color Sand => Get("Sand", "#B07B3D");
    public static Color SandSoft => Get("SandSoft", "#F5EBDD");
    public static Color Success => Get("Success", "#1F7A4D");
    public static Color SuccessSoft => Get("SuccessSoft", "#E4F2EA");
    public static Color Warning => Get("Warning", "#B4791B");
    public static Color WarningSoft => Get("WarningSoft", "#FBF0DC");
    public static Color Danger => Get("Danger", "#C2453D");
    public static Color DangerSoft => Get("DangerSoft", "#FBEAE8");

    public static Color Get(string key, string fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true &&
            value is Color color)
        {
            return color;
        }

        return Color.FromArgb(fallback);
    }

    public static Color StatusColor(string status)
    {
        return (status ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "completed" => Success,
            "rejected" or "cancelled" or "canceled" => Danger,
            "pending" => Warning,
            "confirmed" or "preparing" or "readyfordelivery" => Accent,
            _ => InkSoft
        };
    }

    public static Color StatusTint(string status)
    {
        return (status ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "completed" => SuccessSoft,
            "rejected" or "cancelled" or "canceled" => DangerSoft,
            "pending" => WarningSoft,
            "confirmed" or "preparing" or "readyfordelivery" => AccentSoft,
            _ => SurfaceMuted
        };
    }

    /// <summary>"ReadyForDelivery" -> "Ready for delivery"</summary>
    public static string StatusText(string status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return "Pending";
        }

        string spaced = System.Text.RegularExpressions.Regex.Replace(
            status, "(\\B[A-Z])", " $1");

        return char.ToUpperInvariant(spaced[0]) + spaced[1..].ToLowerInvariant();
    }
}
