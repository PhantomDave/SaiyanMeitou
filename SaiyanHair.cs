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

    // what a hairstyle becomes in a form, 1 to 3
    public static string For(string? style, int form)
    {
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
