using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

internal sealed class CollectionViewPreference
{
    public string Search { get; set; }
    public string System { get; set; }
    public int Order { get; set; }
    public bool Compact { get; set; }
    public int Group { get; set; }
    public string Genre { get; set; }
    public int Availability { get; set; }
    public bool FavoritesOnly { get; set; }
    public bool ShowHidden { get; set; }
    public bool HideUnsubscribedXbox { get; set; }
}

internal partial class Program
{
    private static string CollectionViewsPath => Path.Combine(Home, "Vistas-colecciones.json");

    private static Dictionary<string, CollectionViewPreference> ReadCollectionViews(string json)
    {
        return String.IsNullOrWhiteSpace(json) ? new Dictionary<string, CollectionViewPreference>() :
            SteamJson().Deserialize<Dictionary<string, CollectionViewPreference>>(json) ?? new Dictionary<string, CollectionViewPreference>();
    }

    private static void SaveCollectionView(string id, CollectionViewPreference view)
    {
        LibraryUserState.Update(CollectionViewsPath, json =>
        {
            var values = ReadCollectionViews(json);
            values[id] = view;
            return SteamJson().Serialize(values);
        });
    }

    private static void CreateArcadeShortcut(Form parent, string title, string id, bool isCollection)
    {
        string name = String.Join("_", title.Split(Path.GetInvalidFileNameChars())).Trim();
        using (var picker = new SaveFileDialog { Filter = "Acceso de Windows (*.lnk)|*.lnk", FileName = name, DefaultExt = "lnk", AddExtension = true })
        {
            if (picker.ShowDialog(parent) != DialogResult.OK) return;
            WriteArcadeShortcut(picker.FileName, Application.ExecutablePath, title, id, isCollection);
        }
    }

    private static void WriteArcadeShortcut(string path, string executable, string title, string id, bool isCollection)
    {
        if (String.IsNullOrWhiteSpace(id) || id.IndexOfAny(new[] { '\r', '\n', '"' }) >= 0)
            throw new InvalidOperationException("El identificador del acceso no es válido.");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        dynamic shortcut = shell.CreateShortcut(path);
        shortcut.TargetPath = executable;
        shortcut.Arguments = (isCollection ? "--collection " : "--entry ") + Quote(id);
        shortcut.WorkingDirectory = Home;
        shortcut.IconLocation = executable + ",0";
        shortcut.Description = "Abrir " + title + " en RuFFy Arcade";
        shortcut.Save();
    }

    private static string RequestedOption(string[] args, string key)
    {
        int position = Array.IndexOf(args, key);
        return (position >= 0 && position + 1 < args.Length) ? args[position + 1] : null;
    }
}
