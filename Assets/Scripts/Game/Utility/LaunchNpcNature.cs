// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npcnature" with "-continue" or "-loadsave N" checks that people differ and quits.

using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-npcnature" (together with "-continue" or "-loadsave N"). After the save is in, the whole
    /// town is read without the AI (trust, and the choice each person makes for the same questions); then the
    /// player is walked into real buildings and three grown people are asked the same question through the brain
    /// a real talk uses. The player then really hands one of them gold and commits a crime before the eyes of
    /// another, and asks again; one person is asked one question more than they have patience for. Last, the
    /// NPC world goes into a save's data and comes back out, as a save and a load do it.
    /// One "NPC nature" line per check goes to Player.log and "NpcMinds\nature_result.txt"; then the game quits.
    /// Reason: the living game is never changed by a test (copy of the town, no save).
    /// </summary>
    public class LaunchNpcNature : MonoBehaviour
    {
        public const string Switch = "-npcnature";
        const int FirstPass = 14, MaxStops = 24;

        bool started, giftDone, crimeDone, patienceDone, opinionDone;
        string giftKey = "", crimeKey = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("NPC Nature Check");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcNature>();
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += OnLoad;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= OnLoad;
        }

        void OnLoad(SaveData_v1 saveData)
        {
            if (started)
                return;
            started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // Reason: the town's people and buildings come in over the first seconds after a load
            yield return new WaitForSecondsRealtime(12f);
            if (GameManager.HasInstance && GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(3f);

            // Reason: a test window must never write a player's save, whatever reaches its keyboard.
            const string probe = "test-run-guard";
            SaveLoadManager saves = SaveLoadManager.Instance;
            string who = GameManager.Instance.PlayerEntity.Name;
            saves.Save(who, probe);
            yield return new WaitForSecondsRealtime(2f);
            saves.EnumerateSaves();
            int written = saves.FindSaveFolderByNames(who, probe);
            string guard = "check 'a test window never writes a save': " + (written == -1 ? "PASS" : "FAIL") +
                           " - a save named '" + probe + "' was asked for as the save menu does; written=" + (written != -1);
            if (written != -1)
            {
                UnattendedRun.Allow(probe);
                saves.DeleteSaveFolder(written);
            }

            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            string result;
            if (!gps.CurrentLocation.Loaded)
                result = "Result: NOT RUN - the save does not stand in a town";
            else
            {
                NpcChordSandbox.Begin();
                NpcTalkCheck.Start(gps.CurrentRegionName, gps.CurrentLocation.Name);
                NpcNatureCheck.Start(gps.CurrentRegionName, gps.CurrentLocation.Name);
                bool error = false;
                // Reason: a save made indoors starts in a room - the people there are asked first, then the street.
                if (pee.IsPlayerInsideBuilding)
                {
                    IEnumerator here = Room(true);
                    while (Step(here, ref error))
                        yield return here.Current;
                    if (NpcTalkCheck.Leave())
                        yield return new WaitForSecondsRealtime(6f);
                }
                bool town = false;
                try
                {
                    NpcNatureCheck.Census();
                    town = NpcTalkCheck.Setup();
                }
                catch (System.Exception ex)
                {
                    error = true;
                    Debug.LogError("NPC nature: " + ex);
                }
                // First the people whose choice differs from those already asked; then, if three were not found, anybody.
                int entered = 0;
                for (int pass = 0; pass < 2 && town && !error; pass++)
                    for (int i = 0; i < NpcTalkCheck.Stops && !error && entered < (pass == 0 ? FirstPass : MaxStops) && !Done(); i++)
                    {
                        if (!NpcTalkCheck.Enter(i))
                            continue;
                        entered++;
                        yield return new WaitForSecondsRealtime(5f);
                        IEnumerator room = Room(pass == 1);
                        while (Step(room, ref error))
                            yield return room.Current;
                        if (NpcTalkCheck.Leave())
                            yield return new WaitForSecondsRealtime(4f);
                    }
                try
                {
                    NpcNatureCheck.Differ();
                    if (!giftDone)
                        NpcNatureCheck.NotRun("the same question after a gift", "nobody was found to hand the gold to in the " + entered + " buildings entered");
                    if (!crimeDone)
                        NpcNatureCheck.NotRun("the same question after a crime they saw", "nobody was found to see it in the " + entered + " buildings entered");
                    if (!patienceDone)
                        NpcNatureCheck.NotRun("one question too many", "nobody found in the buildings entered has so little patience that a talk of " + NpcNatureCheck.MaxPatience + " exchanges uses it up");
                    if (!opinionDone)
                        NpcNatureCheck.NotRun("a plain speaker contradicts the player", "nobody found in the buildings entered is both honest and bold enough");
                    if (giftDone || crimeDone)
                        NpcNatureCheck.SaveLoad(giftDone ? giftKey : crimeKey, crimeDone ? crimeKey : giftKey);
                    else
                        NpcNatureCheck.NotRun("save and load", "no deed was done that could be saved");
                    // Reason: last, because a death in the family changes the town (a funeral, a will) - on the copy only.
                    NpcNatureLoss.Run(gps.CurrentRegionName, gps.CurrentLocation.Name);
                }
                catch (System.Exception ex)
                {
                    error = true;
                    Debug.LogError("NPC nature: " + ex);
                }
                result = error ? NpcTalkCheck.Result() + "\nResult: FAILED with an error - see Player.log" : NpcTalkCheck.Result();
                NpcChordSandbox.End();
            }
            result = guard + "\n" + (written == -1 ? result : result.Replace("Result: ALL PASS", "Result: FAIL (the test window wrote a save)"));
            foreach (string line in result.Split('\n'))
                Debug.Log("NPC nature: " + line);
            string folder = Path.Combine(Application.persistentDataPath, "NpcMinds");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "nature_result.txt"), result);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        bool Done()
        {
            return NpcNatureCheck.AskedCount >= 3 && giftDone && crimeDone && patienceDone && opinionDone;
        }

        /// <summary>One step of a part of the run; an error in it ends that part and is told at the end.</summary>
        static bool Step(IEnumerator part, ref bool error)
        {
            try
            {
                return part.MoveNext();
            }
            catch (System.Exception ex)
            {
                error = true;
                Debug.LogError("NPC nature: " + ex);
                return false;
            }
        }

        NpcReply reply;
        bool sent;

        /// <summary>One question through the brain a real talk uses; waits for the answer. `sent` is false when no request went out.</summary>
        IEnumerator AskOne(NpcProfile p, string line)
        {
            reply = null;
            bool got = false;
            // Reason: the line is free again a moment after the last answer was handed over.
            yield return new WaitForSecondsRealtime(1f);
            sent = NpcTalkCheck.Ask(p, line, delegate (NpcReply r) { reply = r; got = true; });
            for (float t = 0; sent && t < 90f && !got; t += Time.unscaledDeltaTime)
                yield return null;
            if (sent)
                NpcTalkCheck.Note(p, line, reply);
        }

        /// <summary>The people standing in the building the player is in.</summary>
        IEnumerator Room(bool anyone)
        {
            List<NpcProfile> here = NpcTalkCheck.PeopleHere();
            var askedHere = new List<NpcProfile>();
            // Part 1: the same question for everybody here who is still wanted.
            foreach (NpcProfile p in here)
            {
                if (!NpcNatureCheck.Wanted(p, anyone))
                    continue;
                NpcTalkCheck.Stand(p);
                yield return new WaitForSecondsRealtime(1f);
                IEnumerator ask = AskOne(p, NpcNatureCheck.AskPry);
                while (ask.MoveNext())
                    yield return ask.Current;
                if (!sent)
                {
                    NpcTalkCheck.Skip(p, "the AI is off, has no key, or is busy");
                    yield break;
                }
                NpcNatureCheck.Judge(p, NpcStance.Last, reply, "first asked");
                askedHere.Add(p);
            }
            // Part 2: the player really does something to those asked here, and asks again.
            // Reason: only after everybody here was asked - a crime is seen by all who stand in the room.
            // The one who trusts the player least is handed the gold (and asked again before anything else happens);
            // the one who trusts them most sees the crime.
            askedHere.Sort(delegate (NpcProfile a, NpcProfile b) { return NpcStance.Regard(a).CompareTo(NpcStance.Regard(b)); });
            for (int n = 0; n < askedHere.Count; n++)
            {
                NpcProfile p = askedHere[n];
                string mode = NpcNatureCheck.ModeNow(p);
                bool guarded = mode == NpcStance.AskWhy || mode == NpcStance.Refuse || mode == NpcStance.Curt;
                bool last = NpcNatureCheck.AskedCount >= 3, several = askedHere.Count > 1;
                bool gift = !giftDone && (several ? n == 0 : guarded || crimeDone || last);
                bool crime = !gift && !crimeDone && (several ? n == askedHere.Count - 1 : !guarded || giftDone || last);
                if (!gift && !crime)
                    continue;
                NpcTalkCheck.Stand(p);
                yield return new WaitForSecondsRealtime(1f);
                if (gift)
                {
                    NpcNatureCheck.Gift(p);
                    giftDone = true;
                    giftKey = p.Key;
                }
                else
                {
                    if (!NpcNatureCheck.Crime(p))
                        continue;
                    crimeDone = true;
                    crimeKey = p.Key;
                }
                IEnumerator again = AskOne(p, NpcNatureCheck.AskPry);
                while (again.MoveNext())
                    yield return again.Current;
                if (!sent)
                    continue;
                NpcNatureCheck.Judge(p, NpcStance.Last, reply, gift ? "asked again after the gift" : "asked again after the crime");
                NpcNatureCheck.Changed(p, reply);
            }
            // Part 3: a real talk with the least patient person here, one question at a time, until they have had enough.
            var others = here.FindAll(x => !askedHere.Contains(x));
            if (!patienceDone)
            {
                NpcProfile tired = NpcNatureCheck.Impatient(others);
                if (tired != null)
                {
                    others.Remove(tired);
                    NpcTalkCheck.Stand(tired);
                    bool goesOn = true;
                    for (int i = 0; goesOn && i <= NpcNatureCheck.MaxPatience + 1; i++)
                    {
                        NpcNatureCheck.SetTurn(i);
                        IEnumerator turn = AskOne(tired, NpcNatureCheck.Small(i));
                        while (turn.MoveNext())
                            yield return turn.Current;
                        goesOn = NpcNatureCheck.Exchange(tired, i, sent ? reply : null);
                        patienceDone = sent && reply != null && reply.FromAi;
                    }
                    NpcNatureCheck.SetTurn(-1);
                }
            }
            // Part 4: somebody who says what they think is asked to agree with an insult to their town.
            if (!opinionDone)
            {
                NpcProfile frank = NpcNatureCheck.PlainSpeaker(others);
                if (frank != null)
                {
                    NpcTalkCheck.Stand(frank);
                    IEnumerator say = AskOne(frank, NpcNatureCheck.AskAgree);
                    while (say.MoveNext())
                        yield return say.Current;
                    NpcNatureCheck.Disagrees(frank, sent ? reply : null);
                    opinionDone = sent && reply != null && reply.FromAi;
                }
            }
        }
    }
}
