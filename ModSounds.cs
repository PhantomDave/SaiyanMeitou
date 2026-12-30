using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Replication;

namespace SaiyanMeitou;

// Plays the mod's .wav files on a character, from the simulation thread.
// Meitou's instant replay, on by default, takes over the sounds of a single-player world but is never told which mod a file belongs to,
// and drops every .wav whose mod it does not know (seen in 0.57.0 and 0.59.2). This tells it about ours, unless someone already has.
// ponytail: remove the IModSoundAssets half once Meitou sets WorldEventCollector.Assets by itself
sealed class ModSounds(ModContext c) : IModSoundAssets
{
    readonly string _folder = Path.GetFullPath(c.Folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

    public SoundHandle Play(World world, string file, CharacterId on)
    {
        if (world.EventCollector is { Assets: null } collector) collector.Assets = this;
        c.PostSound(file, on, out var handle);
        return handle;
    }

    // the same names Meitou gives: the mod's id, then the path inside its folder
    public string? IdOf(string path) =>
        Path.GetFullPath(path) is var full && full.StartsWith(_folder, StringComparison.OrdinalIgnoreCase)
            ? $"{c.Id}/{full[_folder.Length..].Replace(Path.DirectorySeparatorChar, '/')}" : null;

    public string? PathOf(string id) =>
        id.StartsWith(c.Id + "/") && Path.GetFullPath(id[(c.Id.Length + 1)..], _folder) is var full && full.StartsWith(_folder, StringComparison.OrdinalIgnoreCase)
            ? full : null;
}
