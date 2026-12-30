using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace SaiyanMeitou;

// The hairstyles made for this mod: hair/styles.py draws them, hair/build.py writes the meshes in mod/hair.
static class SaiyanHair
{
    // the first is what every other hairstyle turns into
    static readonly string[] Families = ["Goku", "Vegeta", "Trunks", "Gohan", "Broly"];

    // in players' saves: do not change it
    public static string Id(string style) => $"{style}-SaiyanMeitou.mod";

    static readonly (float Hue, float Saturation, float Brightness) Gold = (13, 80, 100), Red = (98, 85, 75), Blue = (54, 75, 100), Rose = (92, 45, 100);

    // hue, saturation and brightness sliders of the character editor, 0 to 100
    public static (float Hue, float Saturation, float Brightness) Colour(int form) => form switch { 4 => Red, 5 => Blue, 6 => Rose, _ => Gold };

    // the aura
    public static Vector3 Glow(int form) => form switch { 4 => new(1f, 0.15f, 0.1f), 5 => new(0.1f, 0.5f, 1f), 6 => new(1f, 0.25f, 0.6f), _ => new(1f, 0.8f, 0.2f) };

    // what a hairstyle becomes in a form. A God (4) keeps their own, Blue (5) and Rosé (6) have the shape of Super Saiyan
    public static string? For(string? style, int form)
    {
        if (form == 4) return style;
        if (form > 4) form = 1;
        if (form == 3) return Id("ssj3");
        string family = Families.FirstOrDefault(f => Id(f.ToLowerInvariant()) == style) ?? Families[0];
        return Id($"{family.ToLowerInvariant()}_ssj{form}");
    }

    public static void AddTo(ModDataContext c)
    {
        Add(c, "ssj3", "Saiyan: Super Saiyan 3", playable: false);
        foreach (string family in Families)
        {
            string style = family.ToLowerInvariant();
            Add(c, style, $"Saiyan: {family}", playable: true); // the name the character editor shows
            foreach (int form in (int[])[1, 2]) Add(c, $"{style}_ssj{form}", $"Saiyan: {family}, Super Saiyan {form}", playable: false);
        }

        // for the character editor. The first number is how often the game gives the hairstyle to a new character: never
        foreach (var race in c.Data.OfType(FcsRecordType.Race).Where(r => r.BaseName.Contains("Saiyan")).ToArray())
            c.Edit(race.StringId).References["hairs"] = [.. Families.Select(f => new FcsReference(Id(f.ToLowerInvariant()), 0, 0, 0))];
    }

    static void Add(ModDataContext c, string style, string name, bool playable)
    {
        const string Strands = @".\data\character\hair\textures\Texture HairMod_Female03_LO.dds"; // Kenshi's own

        var hair = c.Add(Id(style), FcsRecordType.Attachment, name);
        hair.Bools["playable"] = playable;
        hair.Ints["attach slot"] = 2; // hair
        // blue is the brightness of the strands, alpha cuts them out
        hair.Ints["hair diffuse channel"] = 2;
        hair.Ints["hair alpha channel"] = 3;
        hair.Ints["alpha rejection"] = 80;
        hair.Floats["mipmap bias"] = -2;
        hair.Floats["specular"] = 0;
        foreach (var (suffix, sex) in (ReadOnlySpan<(string, string)>)[("", "male"), (" female", "female")])
        {
            string mesh = $"ssjhair_{style}_{sex}.mesh";
            if (!File.Exists(Path.Combine(c.Folder, mesh))) c.LogError($"Missing {mesh}: install the mod again");
            hair.Filenames["mesh" + suffix] = $@".\mods\SaiyanMeitou\{mesh}";
            hair.Filenames["texture map" + suffix] = Strands;
            // nothing painted on the scalp, as for Kenshi's "Bald": the mesh covers it
            hair.Filenames["head texture" + suffix] = "";
            hair.Ints["head alpha channel" + suffix] = 1;
            hair.Ints["head channel" + suffix] = 0;
        }
    }
}
