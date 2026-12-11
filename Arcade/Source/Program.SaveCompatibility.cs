using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
    private static void ShowCompatibility(Form parent, Entry game, SaveProfileStore store)
    {
        try
        {
            string executable = game.exe;
            string folder = store.GetFolder(executable);
            if (!File.Exists(executable))
                throw new IOException("Localiza el motor antes de anotar su compatibilidad.");

            string identity = CompatibilityStore.Fingerprint(executable, folder, game.args);
            string version = FileVersionInfo.GetVersionInfo(executable).FileVersion;
            if (String.IsNullOrWhiteSpace(version)) version = "Versión sin metadatos";
            string directory = Path.Combine(SaveProfilesRoot, "Compatibilidad");
            var log = new CompatibilityStore(directory, game.id);
            CompatibilityRecord[] records = log.Read();
            CompatibilityRecord current = records.FirstOrDefault(record => record.Identity == identity);
            CompatibilityRecord lastKnown = records.FirstOrDefault(record => record.Checks.Count != 0);

            using (var dialog = new Form
            {
                Text = "Compatibilidad · " + game.title, StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(630, 400), MinimumSize = new Size(510, 350), AutoScaleMode = AutoScaleMode.Dpi
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 8 };
                for (int i = 0; i < 7; i++)
                    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                dialog.Controls.Add(layout);
                string currentProfile = folder ?? "sin carpeta vinculada";
                layout.Controls.Add(new Label { AutoSize = true, Text = version + " · " + currentProfile }, 0, 0);
                layout.Controls.Add(new Label
                {
                    AutoSize = true,
                    Text = current != null ? "Existe evidencia para esta combinación."
                        : lastKnown == null ? "Esta combinación todavía no se ha comprobado."
                        : "El motor, los argumentos o el perfil difieren de la última combinación comprobada (" + lastKnown.Version + ")."
                }, 0, 1);
                var checks = new[]
                {
                    new CheckBox { AutoSize = true, Text = "Arranque comprobado", Name = "arranque" },
                    new CheckBox { AutoSize = true, Text = "Controles comprobados", Name = "controles" },
                    new CheckBox { AutoSize = true, Text = "Partida guardada y reabierta", Name = "guardado" }
                };
                for (int i = 0; i < checks.Length; i++)
                {
                    var check = checks[i];
                    if (current != null && current.Checks.TryGetValue(check.Name, out CompatibilityCheck evidence))
                    {
                        check.Checked = true;
                        check.Text += " · " + evidence.At.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
                    }
                    layout.Controls.Add(check, 0, i + 2);
                }

                string launchSession = LatestConfirmedSession(game.id);
                var bind = new CheckBox
                {
                    AutoSize = true, Enabled = launchSession != null,
                    Text = launchSession == null ? "Sin sesión observada para vincular" :
                        "Vincular la sesión observada " + launchSession.Substring(0, 8)
                };
                layout.Controls.Add(bind, 0, 5);
                var save = new Button { AutoSize = true, Text = "Guardar comprobación" };
                layout.Controls.Add(save, 0, 6);
                var feedback = new Label
                {
                    AutoSize = true, Dock = DockStyle.Top,
                    Text = ProfileArgument(game) == "--user"
                        ? "El directorio propio de Dolphin incluye su configuración de controles y vídeo."
                        : ProfileArgument(game) == CemuProfileArgument ? "La carpeta mlc01 de Cemu separa los datos de la consola. Los controles y el vídeo se configuran en Cemu."
                        : "La confirmación es local. La configuración de controles y vídeo depende del motor."
                };
                layout.Controls.Add(feedback, 0, 7);
                save.Click += (_, _) =>
                {
                    try
                    {
                        if (CompatibilityStore.Fingerprint(executable, folder, game.args) != identity ||
                            !String.Equals(folder, store.GetFolder(executable), StringComparison.OrdinalIgnoreCase))
                            throw new IOException("La combinación cambió. Vuelve a abrir la ficha.");
                        log.Mark(identity, version, currentProfile, checks.Where(item => item.Checked).Select(item => item.Name),
                            bind.Checked ? launchSession : null);
                        dialog.Close();
                    }
                    catch (Exception error) { feedback.Text = error.Message; }
                };
                dialog.ShowDialog(parent);
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(parent, error.Message, "Compatibilidad", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static string LatestConfirmedSession(string editionId)
    {
        string path = Path.Combine(Home, "Historial-arranques.tsv");
        if (!File.Exists(path)) return null;
        string last = null;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] fields = line.Split('\t');
                if (fields.Length >= 6 && fields[2] == "Confirmed" &&
                    String.Equals(fields[5], editionId, StringComparison.Ordinal) &&
                    Guid.TryParseExact(fields[4], "N", out _))
                    last = fields[4];
            }
        }
        return last;
    }
}

internal sealed class CompatibilityStore
{
    private readonly string path;
    private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();
    private static readonly string[] Supported = { "arranque", "controles", "guardado" };

    public CompatibilityStore(string directory, string gameId)
    {
        if (String.IsNullOrEmpty(gameId)) throw new ArgumentException("La ficha no tiene identificador.");
        using (var algorithm = SHA256.Create())
            path = Path.Combine(directory, Hex(algorithm.ComputeHash(Encoding.UTF8.GetBytes(gameId))) + ".json");
    }

    public static string Fingerprint(string executable, string folder, string[] arguments)
    {
        using (var algorithm = SHA256.Create())
        using (var stream = new FileStream(executable, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            string binary = Hex(algorithm.ComputeHash(stream));
            string identity = String.Join("\0", new[] { Path.GetFullPath(executable).ToUpperInvariant(),
                folder?.ToUpperInvariant() ?? "", binary }.Concat(arguments ?? Array.Empty<string>()));
            return Hex(algorithm.ComputeHash(Encoding.UTF8.GetBytes(identity)));
        }
    }

    private static string Hex(byte[] value) => BitConverter.ToString(value).Replace("-", "");

    private static List<CompatibilityRecord> Parse(string json)
    {
        return String.IsNullOrWhiteSpace(json) ? new List<CompatibilityRecord>() :
            Serializer.Deserialize<List<CompatibilityRecord>>(json) ?? new List<CompatibilityRecord>();
    }

    public CompatibilityRecord[] Read() => Parse(LibraryUserState.Read(path)).OrderByDescending(item => item.Updated).ToArray();

    public void Mark(string identity, string version, string profile, IEnumerable<string> selected, string session)
    {
        var statuses = new HashSet<string>(selected, StringComparer.Ordinal);
        if (!statuses.IsSubsetOf(Supported))
            throw new ArgumentException("Comprobación de compatibilidad desconocida.");
        if (session != null && !Guid.TryParseExact(session, "N", out _))
            throw new ArgumentException("Identificador de sesión inválido.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        LibraryUserState.Update(path, contents =>
        {
            var records = Parse(contents);
            CompatibilityRecord record = records.FirstOrDefault(item => item.Identity == identity);
            if (record == null)
            {
                record = new CompatibilityRecord { Identity = identity };
                records.Add(record);
            }
            record.Profile = profile;
            record.Version = version;
            record.Updated = DateTimeOffset.UtcNow;
            foreach (string key in Supported)
            {
                if (!statuses.Contains(key))
                    record.Checks.Remove(key);
                else if (!record.Checks.ContainsKey(key) || session != null)
                    record.Checks[key] = new CompatibilityCheck { At = record.Updated, Session = session };
            }
            return Serializer.Serialize(records);
        });
    }
}

internal sealed class CompatibilityRecord
{
    public string Identity { get; set; }
    public string Version { get; set; }
    public string Profile { get; set; }
    public DateTimeOffset Updated { get; set; }
    public Dictionary<string, CompatibilityCheck> Checks { get; set; } = new Dictionary<string, CompatibilityCheck>();
}

internal sealed class CompatibilityCheck
{
    public DateTimeOffset At { get; set; }
    public string Session { get; set; }
}
