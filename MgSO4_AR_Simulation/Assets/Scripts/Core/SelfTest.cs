#if MGSO4_READY
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// QA helper: when the player is launched with "-selftest" (add "-ar" for Arabic) it opens every menu
    /// page and taps every button, switch and tab on it, then does the same on every step of the AR
    /// scenario. Each tap starts from a fresh copy of the page. Errors and exceptions logged during a tap
    /// are written to BuildLogs/selftest_en.txt (or _ar) next to the tap. Not used in normal runs.
    /// </summary>
    public class SelfTest : MonoBehaviour
    {
        public static bool Running { get; private set; }

        StreamWriter log;
        string context = "start";
        int errors, taps;
        readonly List<string> errorLines = new List<string>();

        static readonly string[] MenuPages =
        {
            "home", "learn", "dose", "quiz", "results", "help", "participant", "settings", "case",
            "questionnaires", "whatsnew", "updates", "progress", "guide"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-selftest") < 0) return;
            Running = true;
            Application.runInBackground = true;     // keep tapping when another window has focus
            var go = new GameObject("SelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<SelfTest>();
        }

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (msg.Contains("Vuforia")) return;       // the marker library is not part of the desktop build
            errors++;
            string first = string.IsNullOrEmpty(stack) ? "" : stack.Split('\n')[0];
            string line = $"  ERROR [{context}] {type}: {msg} | {first}";
            errorLines.Add(line);
            log?.WriteLine(line);
            log?.Flush();
        }

        IEnumerator Start()
        {
            bool ar = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ar") >= 0;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../BuildLogs"));
            Directory.CreateDirectory(dir);
            log = new StreamWriter(Path.Combine(dir, ar ? "selftest_ar.txt" : "selftest_en.txt"), false, new UTF8Encoding(false));
            log.AutoFlush = true;     // a hang must still show the last control tapped
            log.WriteLine($"Self-test {Application.productName} {Application.version}  {System.DateTime.Now:yyyy-MM-dd HH:mm}  language {(ar ? "ar" : "en")}");
            PlayerPrefs.SetString(AppSettings.KeyARMode, "3D");
            yield return new WaitForSeconds(2.5f);
            L10n.SetLanguage(ar ? "ar" : "en");
            yield return new WaitForSeconds(0.5f);

            // ---- menu pages
            foreach (var page in MenuPages)
            {
                yield return OpenPage(page);
                int count = Targets().Count;
                log.WriteLine($"[page {page}] {count} controls");
                for (int i = 0; i < count; i++)
                {
                    yield return OpenPage(page);
                    var list = Targets();
                    if (i >= list.Count) break;
                    yield return Tap(page, list[i]);
                    if (SceneManager.GetActiveScene().name != "Menu")
                    {
                        log.WriteLine($"    opened scene {SceneManager.GetActiveScene().name}");
                        yield return new WaitForSeconds(2.5f);
                        SceneManager.LoadScene("Menu");
                        yield return new WaitForSeconds(2.5f);
                    }
                }
                log.Flush();
            }

            // ---- AR scenario: every step, every control on it
            SceneManager.LoadScene("ARSim");
            yield return new WaitForSeconds(3f);
            var sim = FindFirstObjectByType<ARSimController>();
            var stepList = ScenarioData.Build();
            int steps = stepList.Length;
            for (int s = 0; s < steps && sim != null; s++)
            {
                sim.DebugShowStep(s);
                yield return new WaitForSeconds(0.8f);
                int count = Targets().Count;
                log.WriteLine($"[step {s} {stepList[s].Id}] {count} controls");
                for (int i = 0; i < count; i++)
                {
                    sim = FindFirstObjectByType<ARSimController>();
                    if (sim == null) break;
                    sim.DebugFullScreen(false);
                    sim.DebugShowStep(s);
                    yield return new WaitForSeconds(0.5f);
                    var list = Targets();
                    if (i >= list.Count) break;
                    if (Label(list[i]).Contains("menu") || list[i].name == "Back") { log.WriteLine($"    skip {Label(list[i])} (goes to the menu)"); continue; }
                    yield return Tap("step " + s, list[i]);
                    if (SceneManager.GetActiveScene().name != "ARSim")
                    {
                        SceneManager.LoadScene("ARSim");
                        yield return new WaitForSeconds(3f);
                    }
                }
                sim = FindFirstObjectByType<ARSimController>();
                log.Flush();
            }
            if (sim != null)
            {
                context = "explorer";
                sim.DebugExplorer(14f);
                yield return new WaitForSeconds(1.5f);
                context = "debrief";
                sim.DebugDebrief();
                yield return new WaitForSeconds(1f);
                foreach (var t in Targets())
                {
                    if (Label(t).Contains("menu")) continue;
                    yield return Tap("debrief", t);
                    if (SceneManager.GetActiveScene().name != "ARSim") break;
                }
            }

            log.WriteLine();
            log.WriteLine($"Done: {taps} taps, {errors} errors.");
            foreach (var l in errorLines) log.WriteLine(l);
            log.Close();
            log = null;
            yield return new WaitForSeconds(0.3f);
            Application.Quit();
        }

        IEnumerator OpenPage(string page)
        {
            var menu = FindFirstObjectByType<MenuController>();
            if (menu == null) { SceneManager.LoadScene("Menu"); yield return new WaitForSeconds(2.5f); menu = FindFirstObjectByType<MenuController>(); }
            context = page;
            menu.DebugOpen(page);
            yield return new WaitForSeconds(0.45f);
        }

        IEnumerator Tap(string where, GameObject go)
        {
            context = where + " > " + Label(go);
            taps++;
            log?.WriteLine($"  tap {context}");
            int before = errors;
            var slider = go.GetComponent<Slider>();
            if (slider != null)
                slider.value = Mathf.Lerp(slider.minValue, slider.maxValue, slider.normalizedValue > 0.5f ? 0.2f : 0.8f);
            else
            {
                var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerClickHandler);
            }
            yield return new WaitForSeconds(0.35f);
            log?.WriteLine($"  {(errors == before ? "ok " : "ERR")} {context}");
        }

        /// <summary>Everything a user can tap: buttons, toggles, sliders and custom tap areas, in hierarchy order.</summary>
        static List<GameObject> Targets()
        {
            var found = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (mb == null || !mb.isActiveAndEnabled) continue;
                bool tappable = mb is IPointerClickHandler || mb is Slider;
                if (!tappable || mb is InputField || mb is ScrollRect) continue;
                if (mb is Selectable sel && !sel.IsInteractable()) continue;
                if (mb.GetComponentInParent<SelfTest>() != null) continue;
                if (seen.Add(mb.gameObject)) found.Add(mb.gameObject);
            }
            found.Sort((a, b) => string.CompareOrdinal(PathOf(a.transform), PathOf(b.transform)));
            return found;
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder();
            while (t != null) { sb.Insert(0, t.GetSiblingIndex().ToString("D3") + "/"); t = t.parent; }
            return sb.ToString();
        }

        static string Label(GameObject go)
        {
            var text = go.GetComponentInChildren<Text>();
            string s = text != null && !string.IsNullOrEmpty(text.text) ? text.text : go.name;
            s = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", "").Replace('\n', ' ');
            return s.Length > 50 ? s.Substring(0, 50) : s;
        }
    }
}
#endif
