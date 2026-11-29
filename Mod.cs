using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(MiMenu.Mod), "Mi Menu", "1.0.0", "Tu")]
[assembly: MelonGame(null, null)]

namespace MiMenu
{
    public class Mod : MelonMod
    {
        // ---------- Estado ----------
        bool show;
        bool noclip, prevNoclip;
        bool aim, proxAim;
        bool fovOn;
        bool luz, prevLuz;
        float fov = 75f, proxDist = 6f, flySpeed = 6f, gameSpeed = 1f;
        string targetName = "Granny";
        string filter = "";
        string clsName = "";
        string mthName = "";

        Rect win = new Rect(10, 45, 400, 470);
        Vector2 scroll;
        GUI.WindowFunction winFunc;

        Transform target;
        CharacterController cc;
        float nextFind;

        bool flyF, flyB, flyU, flyD;

        Color oldAmbient;
        float oldIntensity;

        public override void OnInitializeMelon()
        {
            winFunc = new Action<int>(Draw);
            LoggerInstance.Msg("Mi Menu cargado.");
        }

        // ---------- Interfaz ----------
        public override void OnGUI()
        {
            float s = Mathf.Max(1f, Screen.height / 540f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

            if (GUI.Button(new Rect(5, 5, 80, 32), show ? "CERRAR" : "MENU"))
                show = !show;

            if (show)
                win = GUI.Window(7331, win, winFunc, "Mi Menu");

            if (noclip)
            {
                float w = Screen.width / s;
                float h = Screen.height / s;
                if (GUI.RepeatButton(new Rect(w - 110, h - 190, 100, 55), "ADELANTE")) flyF = true;
                if (GUI.RepeatButton(new Rect(w - 110, h - 130, 100, 55), "ATRAS")) flyB = true;
                if (GUI.RepeatButton(new Rect(w - 220, h - 190, 100, 55), "SUBIR")) flyU = true;
                if (GUI.RepeatButton(new Rect(w - 220, h - 130, 100, 55), "BAJAR")) flyD = true;
            }

            GUI.matrix = old;
        }

        void Draw(int id)
        {
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label("--- Jugador ---");
            noclip = GUILayout.Toggle(noclip, "Noclip (usa los botones de la derecha)");
            GUILayout.Label("Velocidad noclip: " + flySpeed.ToString("0.0"));
            flySpeed = GUILayout.HorizontalSlider(flySpeed, 1f, 30f);

            fovOn = GUILayout.Toggle(fovOn, "Cambiar FOV");
            GUILayout.Label("FOV: " + fov.ToString("0"));
            fov = GUILayout.HorizontalSlider(fov, 40f, 130f);

            GUILayout.Label("Velocidad del juego: " + gameSpeed.ToString("0.0"));
            float ns = GUILayout.HorizontalSlider(gameSpeed, 0.2f, 3f);
            if (Mathf.Abs(ns - gameSpeed) > 0.001f)
            {
                gameSpeed = ns;
                Time.timeScale = ns;
            }

            luz = GUILayout.Toggle(luz, "Luz total (ver todo)");

            GUILayout.Space(8);
            GUILayout.Label("--- Aim ---");
            GUILayout.Label("Nombre del objeto objetivo:");
            string tn = GUILayout.TextField(targetName);
            if (tn != targetName) { targetName = tn; target = null; }
            aim = GUILayout.Toggle(aim, "Aim (siempre te sigue con la mirada)");
            proxAim = GUILayout.Toggle(proxAim, "Aim por cercanía (solo si estás cerca)");
            GUILayout.Label("Distancia: " + proxDist.ToString("0.0"));
            proxDist = GUILayout.HorizontalSlider(proxDist, 1f, 30f);

            GUILayout.Space(8);
            GUILayout.Label("--- Buscador (resultados en Latest.log) ---");
            GUILayout.Label("Texto a buscar (ej: granny, health, damage, fall):");
            filter = GUILayout.TextField(filter);
            if (GUILayout.Button("Buscar objetos de la escena")) FindObjs();
            if (GUILayout.Button("Buscar clases del juego")) ListTypes();

            GUILayout.Space(8);
            GUILayout.Label("--- Bloquear un método (God Mode, caída) ---");
            GUILayout.Label("Clase (nombre exacto):");
            clsName = GUILayout.TextField(clsName);
            if (GUILayout.Button("Listar métodos de la clase")) ListMethods();
            GUILayout.Label("Método a bloquear:");
            mthName = GUILayout.TextField(mthName);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("BLOQUEAR")) BlockMethod(true);
            if (GUILayout.Button("QUITAR BLOQUEO")) BlockMethod(false);
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0, 0, 10000, 22));
        }

        // ---------- Lógica ----------
        public override void OnLateUpdate()
        {
            Camera cam = Camera.main;

            if (Time.time >= nextFind)
            {
                nextFind = Time.time + 1f;
                try
                {
                    if (cc == null && cam != null) cc = cam.GetComponentInParent<CharacterController>();
                    if (cc == null) cc = UnityEngine.Object.FindObjectOfType<CharacterController>();
                    if (target == null && targetName.Length > 0)
                    {
                        GameObject go = GameObject.Find(targetName);
                        if (go != null) target = go.transform;
                    }
                }
                catch (Exception e) { LoggerInstance.Warning(e.Message); }
            }

            // FOV
            if (fovOn && cam != null) cam.fieldOfView = fov;

            // Luz total
            if (luz != prevLuz)
            {
                if (luz)
                {
                    oldAmbient = RenderSettings.ambientLight;
                    oldIntensity = RenderSettings.ambientIntensity;
                }
                else
                {
                    RenderSettings.ambientLight = oldAmbient;
                    RenderSettings.ambientIntensity = oldIntensity;
                }
                prevLuz = luz;
            }
            if (luz)
            {
                RenderSettings.ambientLight = Color.white;
                RenderSettings.ambientIntensity = 1.6f;
            }

            // Noclip
            if (noclip != prevNoclip)
            {
                if (cc != null) cc.enabled = !noclip;
                prevNoclip = noclip;
            }
            if (noclip && cam != null)
            {
                if (cc != null && cc.enabled) cc.enabled = false;

                Vector3 d = Vector3.zero;
                if (flyF) d += cam.transform.forward;
                if (flyB) d -= cam.transform.forward;
                if (flyU) d += Vector3.up;
                if (flyD) d -= Vector3.up;
                try
                {
                    d += cam.transform.right * Input.GetAxis("Horizontal");
                    d += cam.transform.forward * Input.GetAxis("Vertical");
                }
                catch { }

                Transform root = cc != null ? cc.transform : cam.transform;
                root.position += d * flySpeed * Time.deltaTime;
            }
            flyF = flyB = flyU = flyD = false;

            // Aim
            if (cam != null && target != null)
            {
                float dist = Vector3.Distance(cam.transform.position, target.position);
                if (aim || (proxAim && dist <= proxDist))
                {
                    Vector3 dir = (target.position + Vector3.up * 1.2f) - cam.transform.position;
                    if (dir.sqrMagnitude > 0.0001f)
                        cam.transform.rotation = Quaternion.LookRotation(dir);
                }
            }
        }

        // ---------- Buscadores ----------
        void FindObjs()
        {
            try
            {
                int n = 0;
                foreach (GameObject go in UnityEngine.Object.FindObjectsOfType<GameObject>())
                {
                    if (filter.Length > 0 && go.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    LoggerInstance.Msg("OBJETO: " + go.name + "  pos=" + go.transform.position);
                    if (++n >= 80) break;
                }
                LoggerInstance.Msg("Objetos encontrados: " + n);
            }
            catch (Exception e) { LoggerInstance.Error(e.ToString()); }
        }

        static IEnumerable<Type> SafeTypes(Assembly asm)
        {
            try { return asm.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
        }

        Assembly GameAsm()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
        }

        Type FindType(string name)
        {
            Assembly asm = GameAsm();
            if (asm == null || string.IsNullOrEmpty(name)) return null;
            return SafeTypes(asm).FirstOrDefault(t => t.Name == name || t.FullName == name);
        }

        void ListTypes()
        {
            try
            {
                Assembly asm = GameAsm();
                if (asm == null) { LoggerInstance.Warning("No encontré Assembly-CSharp."); return; }
                int n = 0;
                foreach (Type t in SafeTypes(asm))
                {
                    if (filter.Length > 0 && t.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    LoggerInstance.Msg("CLASE: " + t.FullName);
                    if (++n >= 120) break;
                }
                LoggerInstance.Msg("Clases encontradas: " + n);
            }
            catch (Exception e) { LoggerInstance.Error(e.ToString()); }
        }

        void ListMethods()
        {
            try
            {
                Type t = FindType(clsName);
                if (t == null) { LoggerInstance.Warning("No existe la clase: " + clsName); return; }
                BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic |
                                 BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                foreach (MethodInfo m in t.GetMethods(f))
                {
                    if (m.Name.StartsWith("get_") || m.Name.StartsWith("set_") || m.Name.StartsWith("NativeMethodInfoPtr")) continue;
                    LoggerInstance.Msg("METODO: " + t.Name + "." + m.Name + " -> " + m.ReturnType.Name);
                }
            }
            catch (Exception e) { LoggerInstance.Error(e.ToString()); }
        }

        // ---------- Bloqueo de métodos (God Mode, daño por caída, etc.) ----------
        static bool Skip() { return false; }

        void BlockMethod(bool block)
        {
            try
            {
                Type t = FindType(clsName);
                if (t == null) { LoggerInstance.Warning("No existe la clase: " + clsName); return; }
                BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic |
                                 BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                int n = 0;
                foreach (MethodInfo m in t.GetMethods(f))
                {
                    if (m.Name != mthName || m.IsAbstract || m.ContainsGenericParameters) continue;
                    if (block)
                    {
                        HarmonyInstance.Patch(m, prefix: new HarmonyMethod(
                            typeof(Mod).GetMethod(nameof(Skip), BindingFlags.Static | BindingFlags.NonPublic)));
                    }
                    else
                    {
                        HarmonyInstance.Unpatch(m, HarmonyPatchType.Prefix, HarmonyInstance.Id);
                    }
                    n++;
                }
                LoggerInstance.Msg((block ? "Bloqueado: " : "Desbloqueado: ") + clsName + "." + mthName + " (" + n + ")");
            }
            catch (Exception e) { LoggerInstance.Error(e.ToString()); }
        }
    }
}
