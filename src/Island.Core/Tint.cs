namespace Island.Core;

public readonly record struct Rgb(double R, double G, double B)
{
    public static readonly Rgb White = new(255, 255, 255), Ink = new(11, 13, 18), Black = new(0, 0, 0);
    static double Linear(double v) { v /= 255; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
    public double Light => .2126 * Linear(R) + .7152 * Linear(G) + .0722 * Linear(B);
    public Rgb Mix(Rgb other, double t) => new(R + (other.R - R) * t, G + (other.G - G) * t, B + (other.B - B) * t);
    public Rgb Times(double k) => new(Math.Min(255, R * k), Math.Min(255, G * k), Math.Min(255, B * k));
    public Rgb Vivid(double k)
    {
        double l = .213 * R + .715 * G + .072 * B;
        double F(double v) => Math.Clamp(l + (v - l) * k, 0, 255);
        return new(F(R), F(G), F(B));
    }
    public static double Contrast(Rgb a, Rgb b) { double x = a.Light, y = b.Light; return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
}

/// <summary>How the glass is coloured so that what's written on it stays readable.</summary>
public readonly record struct Tint(bool IsLight, Rgb Color, double Alpha, double Dim)
{
    static Rgb Mean(IReadOnlyList<Rgb> px) => new(px.Average(p => p.R), px.Average(p => p.G), px.Average(p => p.B));
    static Rgb Median(IReadOnlyList<Rgb> px)
    {
        double M(Func<Rgb, double> f) => px.Select(f).Order().ElementAt(px.Count / 2);
        return new(M(p => p.R), M(p => p.G), M(p => p.B));
    }

    static Rgb Smoke(Rgb c)
    {
        const double wanted = .05;
        double k = 0;
        if (c.Light > wanted) { while (k < .95 && c.Times(1 - k).Light > wanted) k += .02; return c.Times(1 - k); }
        Rgb Up(double x) => new Rgb(Math.Min(235, (c.R + 4) * (1 + x * 5)), Math.Min(235, (c.G + 4) * (1 + x * 5)), Math.Min(235, (c.B + 4) * (1 + x * 5))).Mix(Rgb.White, x * .12);
        while (k < 1 && Up(k).Light < wanted) k += .02;
        return Up(k);
    }

    public static Tint ForIsland(IReadOnlyList<Rgb> behind, bool wasLight)
    {
        Rgb mean = Mean(behind), median = Median(behind);
        bool light = wasLight ? mean.Light >= .27 : mean.Light > .36;
        Rgb text = light ? Rgb.Ink : Rgb.White, tint = light ? mean.Mix(Rgb.White, .8) : Smoke(median);
        var soft = behind.Select(p => p.Mix(mean, .38)).ToArray();
        double a = light ? .1 : mean.Light < .05 ? .3 : .12;
        for (; a < .78; a += .02) if (soft.All(p => Rgb.Contrast(text, p.Mix(tint, a)) >= 4.5)) break;
        return new(light, tint, a, 1);
    }

    public static Tint ForWindow(IReadOnlyList<Rgb> behind, bool? wasLight)
    {
        Rgb mean = Mean(behind), median = Median(behind);
        bool light = mean.Light + (wasLight == null ? 0 : wasLight.Value ? .03 : -.03) > .13;
        Rgb text = light ? Rgb.Ink : Rgb.White, tint = light ? mean.Mix(Rgb.White, .82) : Smoke(median);
        var soft = behind.Select(p => p.Mix(mean, light ? .12 : .4).Vivid(1.8)).ToArray();
        bool Good(double dim, double a) => soft.All(p =>
        {
            var g = p.Times(dim).Mix(tint, a);
            if (!light) g = g.Mix(Rgb.Black, .14).Mix(Rgb.White, .07);
            return Rgb.Contrast(g.Mix(text, .78), g) >= 4.6;
        });
        double alpha = light ? .3 : .42, d = 1;
        if (light) while (alpha < .92 && !Good(1, alpha)) alpha += .02;
        else while (d > .3 && !Good(d, alpha)) d -= .02;
        return new(light, tint, alpha, d);
    }
}
