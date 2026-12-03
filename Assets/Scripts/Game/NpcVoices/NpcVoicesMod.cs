// NPC Voices - people speak their lines out loud with a free offline neural voice: Piper (default), Kokoro (more
// natural, CPU) or Chatterbox (expressive, graphics card), chosen in the mod settings.
// Other mods (NPC Minds) send lines with ModManager.Instance.SendModMessage("NPC Voices", ...):
//   "Speak"      data: Dictionary<string, object> with "text" (string), "key" (string, same key = same voice),
//                "gender" ("Male"/"Female"), "source" (Transform, GameObject or Component; optional, for 3D sound),
//                "interrupt" (bool, default true), "chatter" (bool, overheard talk; default false)
//   "Stop"       stops all speech
//   "IsSpeaking" callback data: bool
//   "IsReady"    callback data: bool (enabled and Piper installed)
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game;

namespace NpcVoices
{
    public class NpcVoicesMod : MonoBehaviour
    {
        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            Mod mod = initParams.Mod;
            var go = new GameObject(mod.Title);
            DontDestroyOnLoad(go);
            if (mod.HasSettings)
            {
                mod.LoadSettingsCallback = (settings, change) =>
                {
                    VoicePlayer.Enabled = settings.GetBool("Voices", "Enabled");
                    VoicePlayer.SpeakChatter = settings.GetBool("Voices", "StreetChatter");
                    VoicePlayer.Spatial = settings.GetBool("Voices", "FromSpeaker");
                    VoicePlayer.Volume = settings.GetInt("Voices", "Volume") / 100f;
                    VoicePlayer.Speed = settings.GetInt("Voices", "Speed") / 100f;
                    VoicePlayer.AutoDownload = settings.GetBool("Setup", "AutoDownload");
                    VoicePlayer.Engine = Mathf.Clamp(settings.GetInt("Engine", "Voice"), VoiceEngines.PiperChoice, VoiceEngines.OpenRouterChoice);
                    VoicePlayer.CloudStreet = settings.GetBool("Engine", "CloudStreet");
                    NeuralEngine.Expressiveness = settings.GetInt("Engine", "Expressiveness") / 100f;
                };
                mod.LoadSettings();
            }
            go.AddComponent<VoicePlayer>();
            mod.MessageReceiver = OnMessage;
            mod.IsReady = true;
            Debug.Log("NPC Voices ready. Voice folder: " + PiperEngine.Home + (PiperEngine.IsInstalled ? "" : " (Piper not installed yet)") +
                      ", engine choice " + VoicePlayer.Engine + ", cloud street talk " + (VoicePlayer.CloudStreet ? "on" : "off"));
        }

        static void OnMessage(string message, object data, DFModMessageCallback callBack)
        {
            VoicePlayer player = VoicePlayer.Instance;
            switch (message)
            {
                case "Speak":
                    Dictionary<string, object> args = data as Dictionary<string, object>;
                    if (player != null && args != null)
                    {
                        string held = player.Speak(Get<string>(args, "text", ""), Get<string>(args, "key", ""), Get<string>(args, "gender", ""),
                                     SourceOf(args), Get(args, "interrupt", true), Get(args, "chatter", false),
                                     Get(args, "age", -1), Get(args, "child", false), Get<string>(args, "feeling", ""),
                                     Get<string>(args, "voice", ""));
                        if (callBack != null)
                            callBack(message, held);
                    }
                    break;
                case "Stop":
                    if (player != null)
                        player.StopAll();
                    break;
                case "IsSpeaking":
                    if (callBack != null)
                        callBack(message, player != null && player.Speaking);
                    break;
                case "IsReady":
                    if (callBack != null)
                        callBack(message, player != null && player.Available);
                    break;
                default:
                    Debug.LogWarning("NPC Voices: unknown message " + message);
                    break;
            }
        }

        static T Get<T>(Dictionary<string, object> args, string name, T fallback)
        {
            object value;
            return args.TryGetValue(name, out value) && value is T ? (T)value : fallback;
        }

        static Transform SourceOf(Dictionary<string, object> args)
        {
            object value;
            if (!args.TryGetValue("source", out value) || value == null)
                return null;
            Transform t = value as Transform;
            if (t != null)
                return t;
            GameObject go = value as GameObject;
            if (go != null)
                return go.transform;
            Component c = value as Component;
            return c != null ? c.transform : null;
        }
    }
}
