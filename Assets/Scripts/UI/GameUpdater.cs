using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FourPillars.UI
{
    /// <summary>
    /// Asks the page for a new version and builds it from the installed files plus what changed.
    /// Draws nothing: UpdatePanel reads State, Progress and Problem. Shared with other games, see juegos/unity in ezetarsi/projects.
    /// </summary>
    public sealed class GameUpdater : MonoBehaviour
    {
        public enum Step { Idle, Offered, Downloading, Ready, Failed }

        const string NetworkProblem = "Se cortó la descarga. Revisá la conexión y probá de nuevo.";
        const string BuildProblem = "No se pudo armar la versión nueva. Probá de nuevo.";
        const string FolderProblem = "El juego no puede escribir en su carpeta. Movela a otro lugar, por ejemplo al Escritorio, y probá de nuevo.";
        const string InstallProblem = "No se pudo instalar. Probá de nuevo.";
        const string LastKey = "actualizar.numero", TimesKey = "actualizar.veces";

        string address, folder;
        UpdatePlan plan;
        volatile float building;
        volatile bool stop;

        public Step State { get; private set; }
        public UpdateOffer Offer { get; private set; }
        public float Progress { get; private set; }
        public string Problem { get; private set; } = "";
        public event Action Changed;

        string Built => Path.Combine(folder, "lista");
        string Data => Path.Combine(folder, "datos");
        /// <summary>The folder of the executable.</summary>
        static string Home => Path.GetDirectoryName(Application.dataPath);

        /// <summary>Does nothing in the editor.</summary>
        public void Check(string url)
        {
            if (Application.isEditor || Application.platform != RuntimePlatform.WindowsPlayer) return;
            address = url + "/windows";
            folder = Path.Combine(Application.temporaryCachePath, "actualizar");
            StartCoroutine(Ask());
        }

        public void Download()
        {
            if (State != Step.Offered && State != Step.Failed) return;
            Set(Step.Downloading);
            StartCoroutine(Run());
        }

        void OnDestroy() => stop = true;

        void Set(Step step, string problem = "")
        {
            State = step;
            Problem = problem;
            Changed?.Invoke();
        }

        static string From => "desde=" + UnityWebRequest.EscapeURL(Application.version);

        IEnumerator Ask()
        {
            UpdateOffer offer = null;
            yield return Get("?" + From, text => offer = JsonUtility.FromJson<UpdateOffer>(text));
            if (offer == null) yield break;
            if (!offer.hay)
            {
                Clean(folder);
                yield break;
            }
            // Installed twice and the game still says it is old: stop asking.
            if (PlayerPrefs.GetInt(LastKey, -1) == offer.numero && PlayerPrefs.GetInt(TimesKey) >= 2) yield break;
            Offer = offer;
            Set(Step.Offered);
        }

        IEnumerator Run()
        {
            Progress = building = 0f;
            if (!CanWrite())
            {
                Set(Step.Failed, FolderProblem);
                yield break;
            }
            Directory.CreateDirectory(folder);
            // Application can only be read here, not from the threads that check and build.
            string home = Home, built = Built, data = Data;
            Func<string, string> path = relative => Path.Combine(home, relative);
            List<int> without = new List<int>();
            for (int turn = 0; turn < 4; turn++)
            {
                string query = "?" + From + "&sin=" + string.Join(",", without);
                plan = null;
                yield return Get("/" + Offer.numero + "/plan" + query, text => plan = JsonUtility.FromJson<UpdatePlan>(text));
                if (plan == null || plan.archivos == null)
                {
                    // Another version came out in the meantime.
                    UpdateOffer offer = null;
                    yield return Get("?" + From, text => offer = JsonUtility.FromJson<UpdateOffer>(text));
                    if (offer == null || !offer.hay) break;
                    Offer = offer;
                    continue;
                }
                Task<bool> before = Task.Run(() => plan.IsBuilt(built));
                while (!before.IsCompleted) yield return null;
                if (!before.IsFaulted && before.Result)
                {
                    Install();
                    yield break;
                }
                Task<List<int>> check = Task.Run(() => plan.Broken(path));
                while (!check.IsCompleted) yield return null;
                if (check.IsFaulted)
                {
                    Set(Step.Failed, BuildProblem);
                    yield break;
                }
                if (check.Result.Count > 0)
                {
                    without.AddRange(check.Result);
                    continue;
                }
                bool arrived = false;
                yield return Fetch("/" + Offer.numero + "/datos" + query, ok => arrived = ok);
                if (!arrived) break;
                Task build = Task.Run(() => plan.Build(path, data, built, part => building = part, () => stop));
                while (!build.IsCompleted)
                {
                    Progress = 0.9f + 0.1f * building;
                    yield return null;
                }
                Clean(Data);
                if (build.IsFaulted)
                {
                    Debug.LogWarning("Update: " + build.Exception.InnerException);
                    Set(Step.Failed, BuildProblem);
                }
                else Install();
                yield break;
            }
            Set(Step.Failed, NetworkProblem);
        }

        IEnumerator Get(string path, Action<string> read)
        {
            using UnityWebRequest request = UnityWebRequest.Get(address + path);
            request.timeout = 20;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) yield break;
            try { read(request.downloadHandler.text); }
            catch (ArgumentException) { } // Not an answer from the page: keep playing.
        }

        /// <summary>Downloads the parts. If it is cut, goes on from where it stopped.</summary>
        IEnumerator Fetch(string path, Action<bool> done)
        {
            Clean(Data);
            File.WriteAllBytes(Data, new byte[0]);
            long have = 0;
            for (int fails = 0; have < plan.bytes && fails < 5;)
            {
                long before = have;
                using (UnityWebRequest request = UnityWebRequest.Get(address + path + "&salto=" + have))
                {
                    request.downloadHandler = new DownloadHandlerFile(Data, true);
                    UnityWebRequestAsyncOperation sending = request.SendWebRequest();
                    float quiet = 0f;
                    ulong last = 0;
                    while (!sending.isDone && quiet < 30f)
                    {
                        yield return null;
                        quiet = request.downloadedBytes == last ? quiet + Time.unscaledDeltaTime : 0f;
                        last = request.downloadedBytes;
                        Progress = 0.9f * Mathf.Clamp01((have + (float)last) / plan.bytes);
                    }
                    if (!sending.isDone) request.Abort();
                    if (request.responseCode >= 400) break;
                }
                have = new FileInfo(Data).Length;
                fails = have > before ? 0 : fails + 1;
                if (have < plan.bytes) yield return new WaitForSecondsRealtime(1f + fails);
            }
            done(have == plan.bytes);
        }

        static bool CanWrite()
        {
            string probe = Path.Combine(Home, ".prueba-actualizar");
            try
            {
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }

        static void Clean(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception) { } // It stays in the temporary folder, where it does no harm.
        }

        /// <summary>Closes the game, copies the files and opens it again.</summary>
        public void Install()
        {
            Progress = 1f;
            Set(Step.Ready);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            StartCoroutine(Restart());
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Waits for the game to close, copies the new files and opens it again.
        const string Script = @"@echo off
setlocal DisableDelayedExpansion
set VUELTAS=0
:espera
set /a VUELTAS+=1
if %VUELTAS% gtr 60 goto copia
""%SystemRoot%\System32\tasklist.exe"" /FI ""PID eq %ACT_PID%"" /NH 2>nul | ""%SystemRoot%\System32\find.exe"" "" %ACT_PID% "" >nul
if errorlevel 1 goto copia
""%SystemRoot%\System32\ping.exe"" -n 2 127.0.0.1 >nul
goto espera
:copia
""%SystemRoot%\System32\robocopy.exe"" ""%ACT_DE%"" ""%ACT_A%"" /E /IS /IT /R:20 /W:1 >nul
start """" /D ""%ACT_A%"" ""%ACT_A%\%ACT_EXE%""
";

        IEnumerator Restart()
        {
            yield return new WaitForSecondsRealtime(1.2f); // Time to read the message.
            try
            {
                string script = Path.Combine(folder, "instalar.cmd");
                File.WriteAllText(script, Script.Replace("\r\n", "\n").Replace("\n", "\r\n"));
                System.Diagnostics.Process game = System.Diagnostics.Process.GetCurrentProcess();
                System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/d /c \"\"" + script.Replace('/', '\\') + "\"\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = folder
                };
                // The paths go in variables, so accents and spaces survive.
                start.EnvironmentVariables["ACT_PID"] = game.Id.ToString();
                start.EnvironmentVariables["ACT_DE"] = Path.GetFullPath(Built);
                start.EnvironmentVariables["ACT_A"] = Path.GetFullPath(Home);
                start.EnvironmentVariables["ACT_EXE"] = plan.exe.Replace('/', '\\');
                System.Diagnostics.Process.Start(start);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Update: " + error);
                Set(Step.Failed, InstallProblem);
                yield break;
            }
            int times = PlayerPrefs.GetInt(LastKey, -1) == Offer.numero ? PlayerPrefs.GetInt(TimesKey) : 0;
            PlayerPrefs.SetInt(LastKey, Offer.numero);
            PlayerPrefs.SetInt(TimesKey, times + 1);
            PlayerPrefs.Save();
            Application.Quit();
        }
#endif

        /// <summary>The changelog is Markdown: leaves short plain text.</summary>
        public static string PlainNote(string note, int lines, int letters)
        {
            List<string> result = new List<string>();
            foreach (string raw in (note ?? "").Split('\n'))
            {
                string line = System.Text.RegularExpressions.Regex.Replace(raw, @"[*_`#]|\[|\]\([^)]*\)", "").Trim();
                if (line.Length > 0 && result.Count < lines) result.Add(line);
            }
            string text = string.Join("\n", result);
            return text.Length <= letters ? text : text.Substring(0, letters).TrimEnd() + "...";
        }

        public static string Weight(long bytes) => bytes < 1000000 ? "menos de 1 MB" : Mathf.RoundToInt(bytes / 1e6f) + " MB";
    }
}
