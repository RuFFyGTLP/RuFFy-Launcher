using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private static string DirectGameDiagnostic(Entry entry)
    {
        switch (entry.id)
        {
            case "absolum":
                return "Instalado. Tu acceso era por Game Pass; sin suscripci\u00f3n activa, necesitas otra licencia para jugar. Compru\u00e9balo en Xbox.";
            case "fortnite":
                return "Está pendiente verificar el acceso de juego de Epic. Abre la biblioteca de Epic Games y ejecuta Fortnite desde el cliente.";
            default:
                return null;
        }
    }

    private static string PendingGameActionLabel(Entry entry)
    {
        return entry.id == "absolum" ? "Abrir Xbox" :
            entry.id == "fortnite" || IsVerifiedEpicInstallation(entry) ? "Abrir Epic" : null;
    }

    private static bool TryOpenPendingGameClient(Entry entry)
    {
        string appId;
        if (entry.id == "absolum")
        {
            appId = RegisteredApps().FirstOrDefault(id => String.Equals(id,
                "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App", StringComparison.OrdinalIgnoreCase));
        }
        else if (entry.id == "fortnite" || IsVerifiedEpicInstallation(entry))
        {
            appId = RegisteredApps().FirstOrDefault(id => id.EndsWith(
                @"\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe", StringComparison.OrdinalIgnoreCase));
        }
        else
            return false;

        if (String.IsNullOrEmpty(appId))
            throw new InvalidOperationException("Windows no encuentra el cliente. Instálalo o repara su acceso desde Inicio.");
        var plan = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
            Quote(AppsFolderPrefix + appId)) { UseShellExecute = false };
        using (Process.Start(plan)) { }
        return true;
    }

    private static bool ShowLaunchDiagnosis(Form parent, Entry entry, IEnumerable<Entry> games = null)
    {
        using Form dialog = CreateLaunchDiagnosis(entry, games);
        return dialog.ShowDialog(parent) == DialogResult.OK;
    }

    private static Form CreateLaunchDiagnosis(Entry entry, IEnumerable<Entry> games = null, RepairFilePicker picker = null)
    {
        var dialog = new Form
        {
            Text = "Diagnóstico de arranque",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(690, 320),
            MinimumSize = new Size(470, 250),
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        };
        try
        {
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            var details = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, AccessibleName = "Plan y diagnóstico del juego"
            };
            dialog.Controls.Add(details);
            dialog.Controls.Add(actions);
            Button Add(string label, EventHandler handler)
            {
                Button button = GButton(label);
                button.AutoSize = true;
                button.MinimumSize = new Size(120, 34);
                button.Click += handler;
                actions.Controls.Add(button);
                return button;
            }

            Button retry = Add("Continuar desde la ficha", (_, _) => { dialog.DialogResult = DialogResult.OK; });
            retry.Name = "DiagnosticRetry";
            Button repair = null;
            repair = Add("Localizar archivos…", (_, _) =>
            {
                try { ShowRouteRepair(dialog, entry, picker); RefreshDetails(); }
                catch (Exception error) { details.Text = error.Message; }
            });
            repair.Name = "DiagnosticRepair";
            Add("Copiar resumen", (_, _) =>
            {
                string code = Reason(entry).Length == 0 ? "RUTA_VALIDADA" :
                    entry.ownedOnly ? "SOLO_BIBLIOTECA" :
                    IsSteamEntry(entry) ? "REVISAR_EN_STEAM" :
                    IsAppsFolderEntry(entry) || PendingGameActionLabel(entry) != null ? "REVISAR_CLIENTE" :
                    "REVISAR_ARCHIVOS";
                Clipboard.SetText("RuFFy Arcade " + typeof(Program).Assembly.GetName().Version + Environment.NewLine +
                    "Hora UTC: " + DateTimeOffset.UtcNow.ToString("o") + Environment.NewLine +
                    "Plataforma: " + Source(entry) + Environment.NewLine + "Estado: " + code);
            });
            Button profiles = Add("Perfiles y partidas", (_, _) => ShowSaveProfiles(dialog, entry));
            profiles.Visible = Emulator(entry);
            Add("Origen de datos", (_, _) => ShowMetadataOrigins(dialog, entry));
            Add("Editar portada", (_, _) => ShowCoverEditor(dialog, entry));
            if (games != null)
                Add("Progreso personal", (_, _) => ShowPlayProgressEditor(dialog, entry, games));
            Add("Crear acceso…", (_, _) =>
            {
                try { CreateArcadeShortcut(dialog, entry.title, entry.id, false); }
                catch (Exception error) { details.Text = error.Message; }
            });

            void RefreshDetails()
            {
                Entry resolved = ResolvePortableRoute(entry);
                ProcessStartInfo plan = null;
                string issue = null;
                bool connected = entry.ownedOnly && TryThirdPartyStoreAction(entry, out plan, out issue, out _);
                if (!connected)
                {
                    issue = Reason(entry);
                    if (issue.Length == 0)
                    {
                        try { plan = Plan(entry); }
                        catch (InvalidOperationException error) { issue = error.Message; }
                    }
                }
                string executable = connected ? plan?.FileName : resolved.exe;
                string workingDirectory = connected ? plan?.WorkingDirectory : resolved.workingDirectory;
                var shown = new[]
                {
                    entry.title, Source(entry), issue.Length == 0 ? "Ruta validada." : issue, "",
                    "Ejecutable: " + (String.IsNullOrWhiteSpace(executable) ? "pendiente" : executable),
                    "Carpeta de trabajo: " + (workingDirectory ??
                        (String.IsNullOrWhiteSpace(executable) ? "pendiente" : Path.GetDirectoryName(executable))),
                    "Argumentos: " + (plan?.Arguments ?? (connected ? "" : String.Join(" ", (resolved.args ?? Array.Empty<string>()).Select(Quote)))),
                    "Archivos requeridos:"
                };
                details.Lines = shown.Concat((resolved.required ?? Array.Empty<string>())
                    .Select(path => (File.Exists(path) ? "  Disponible: " : "  Pendiente: ") + path))
                    .Concat(new[] { "", "Portada: " + CoverOrigin(entry) })
                    .Select(DiagnosticCredentialText.Redact).ToArray();
                repair.Visible = !entry.ownedOnly && !IsSteamEntry(entry) && !IsAppsFolderEntry(entry) &&
                    PendingGameActionLabel(entry) == null;
                retry.Text = LaunchButtonLabel(entry);
            }

            RefreshDetails();
            return dialog;
        }
        catch
        {
            dialog.Dispose();
            throw;
        }
    }
}
