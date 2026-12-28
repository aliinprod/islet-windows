namespace Island.Core;

public static class About
{
    /// <summary>As in Directory.Build.props, without a last zero.</summary>
    public static readonly string Version = typeof(About).Assembly.GetName().Version is { } v ? v.Build > 0 ? v.ToString(3) : v.ToString(2) : "";
}
