using System.Numerics;
using Meitou.Data.Characters;

namespace SaiyanMeitou;

// The eyebrows are painted on Saiyan Race's head textures: brows.glsl covers them with the colour of the skin next to them.
static class SaiyanFace
{
    // measured on each head's texture; any other head keeps its eyebrows
    static readonly Dictionary<string, Vector3> Skin = new()
    {
        ["1535111-Saiyan Race.mod"] = new(0.839f, 0.620f, 0.506f), // men
        ["1535112-Saiyan Race.mod"] = new(0.937f, 0.682f, 0.588f),
        ["1535113-Saiyan Race.mod"] = new(0.776f, 0.557f, 0.420f),
        ["1535114-Saiyan Race.mod"] = new(0.753f, 0.514f, 0.396f),
        ["1535115-Saiyan Race.mod"] = new(0.808f, 0.573f, 0.451f),
        ["1535105-Saiyan Race.mod"] = new(0.839f, 0.604f, 0.451f), // women
        ["1535107-Saiyan Race.mod"] = new(0.839f, 0.580f, 0.427f),
        ["1535108-Saiyan Race.mod"] = new(0.776f, 0.525f, 0.408f),
        ["1535109-Saiyan Race.mod"] = new(0.839f, 0.604f, 0.451f),
        ["1535110-Saiyan Race.mod"] = new(0.839f, 0.573f, 0.420f),
    };

    // what brows.glsl reads: the skin as the game shades it, and 1 for a man or 2 for a woman. Zero leaves the face alone.
    public static Vector4 WithoutBrows(CharacterAppearance? look) =>
        look?.Head is { } head && Skin.TryGetValue(head.StringId, out var skin)
            ? new(skin * (Vector3.One - look.SkinToneParameter), look.Female ? 2 : 1) : default;
}
