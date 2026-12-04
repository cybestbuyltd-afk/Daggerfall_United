// NPC Minds - the people of a room work its work places (Living World: Professions).
// When the player is inside a building, each person the game draws there who is at work goes from one step of
// their trade to the next: to the forge, the anvil, the bar, a table. The steps and the work places come from
// the profession book; the people are the town's own. A step is only walked to when the way is clear.
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace NpcMinds
{
    public class NpcWorkFloor : MonoBehaviour
    {
        const float Pace = 1.1f;        // metres a second
        const float Far = 14f;          // how far a work place may be from where they stand
        const float Rise = 1.2f;        // not up or down a floor

        class Hand
        {
            public StaticNPC Npc;
            public NpcProfile Who;
            public List<LivingProfessions.Step> Plan;
            public int At = -1;
            public Vector3 Home, Goal;
            public float Until;
            public bool Walking;
            public string Verb = "";
            public int Reached;
        }

        static readonly List<Hand> hands = new List<Hand>();
        static int room, spotsHere = -1;
        static string looked = "";
        float nextLook;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            GameObject go = new GameObject("NPC Minds Work Floor");
            DontDestroyOnLoad(go);
            go.AddComponent<NpcWorkFloor>();
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            // Reason: a talk or a menu stops the clock; the people keep their places until it runs again.
            if (game == null || !game.IsPlayingGame() || GameManager.IsGamePaused)
                return;
            PlayerEnterExit pee = game.PlayerEnterExit;
            if (pee == null || !pee.IsPlayerInsideBuilding || pee.Interior == null)
            {
                hands.Clear();
                room = 0;
                spotsHere = -1;
                return;
            }
            int key = pee.Interior.GetInstanceID();
            if (key != room)
            {
                room = key;
                hands.Clear();
                nextLook = Time.time + 2f;
            }
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 10f;
                Look(pee.Interior, pee.IsPlayerInsideTavern);
            }
            for (int i = 0; i < hands.Count; i++)
                Work(hands[i]);
        }

        // Who in the room is at work and has steps in the book.
        void Look(DaggerfallInterior interior, bool tavern)
        {
            List<LivingProfessions.Spot> spots = LivingProfessions.Stations();
            spotsHere = spots != null ? spots.Count : -1;
            if (spots == null || spots.Count == 0)
                return;
            int hour = NpcRoutine.Hour();
            int drawn = 0, known = 0;
            foreach (StaticNPC n in interior.GetComponentsInChildren<StaticNPC>())
            {
                if (n == null)
                    continue;
                drawn++;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(n));
                known += p != null ? 1 : 0;
                looked = "drawn=" + drawn + " known=" + known + " hour=" + hour;
                if (p == null || !SocietySim.CanAct(p) || hands.Exists(h => h.Npc == n))
                    continue;
                // Reason: a smith standing in their own kitchen at night is not at work, and whoever stands in a
                // tavern without serving there is a guest: a table, the bar, the hearth.
                string where = NpcRoutine.Where(p, hour);
                bool serves = p.Occupation == "innkeeper" || p.Occupation == "cook";
                List<LivingProfessions.Step> plan = tavern && !serves ? NpcTradeWork.Guest()
                                                  : where == NpcRoutine.Work || where == NpcRoutine.Tavern ? NpcTradeWork.Plan(p) : null;
                if (plan == null)
                    continue;
                var hand = new Hand { Npc = n, Who = p, Plan = plan, Home = n.transform.position, Until = Time.time + Random.Range(1f, 12f) };
                // Reason: six guests who all rise at once and go to the same table are a drill, not a tavern.
                hand.At = Random.Range(0, plan.Count);
                hands.Add(hand);
            }
        }

        void Work(Hand h)
        {
            if (h.Npc == null || !h.Npc.gameObject.activeInHierarchy)
                return;
            Transform body = h.Npc.transform;
            if (h.Walking)
            {
                body.position = Vector3.MoveTowards(body.position, h.Goal, Pace * Time.deltaTime);
                if ((body.position - h.Goal).sqrMagnitude > 0.0025f)
                    return;
                h.Walking = false;
                Arrive(h);
                return;
            }
            if (Time.time < h.Until)
                return;
            h.At = (h.At + 1) % h.Plan.Count;
            LivingProfessions.Step step = h.Plan[h.At];
            Vector3 goal;
            if (!Place(h, step, out goal))
            {
                // Reason: no such work place here, or something stands in the way. They keep to what they were doing.
                h.Until = Time.time + 4f;
                return;
            }
            h.Verb = step.Verb;
            h.Goal = goal;
            h.Walking = true;
        }

        void Arrive(Hand h)
        {
            LivingProfessions.Step step = h.Plan[h.At];
            h.Reached++;
            h.Until = Time.time + Random.Range(Mathf.Clamp(step.Min, 10f, 30f), Mathf.Clamp(step.Max, 20f, 60f));
            NpcTradeWork.Seen(h.Who, step.Verb);
            NpcEconomy.Doing(NpcSimStore.Life(h.Who), step.Verb, "it is their working hours");
            DaggerfallAudioSource sound = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallAudioSource : null;
            if (sound != null && step.Sound > 0 && step.Volume > 0f)
                sound.PlayClipAtPoint(step.Sound, h.Goal, Mathf.Clamp01(step.Volume));
        }

        // The spot to stand at for this step: beside the nearest work place of its kind, on their own floor, with a clear way to it.
        static bool Place(Hand h, LivingProfessions.Step step, out Vector3 goal)
        {
            goal = Vector3.zero;
            List<LivingProfessions.Spot> spots = LivingProfessions.Stations();
            if (spots == null)
                return false;
            Vector3 from = h.Npc.transform.position;
            for (int pass = 0; pass < 2; pass++)
            {
                string kind = pass == 0 ? step.Station : step.Fallback;
                if (string.IsNullOrEmpty(kind) || kind == "None")
                    continue;
                LivingProfessions.Spot best = null;
                float bestFar = Far;
                foreach (LivingProfessions.Spot s in spots)
                {
                    if (s.Kind != kind || Mathf.Abs(s.Centre.y - h.Home.y) > Rise || Taken(h, s.Centre))
                        continue;
                    float far = Flat(s.Centre - h.Home).magnitude;
                    if (far < bestFar)
                    {
                        bestFar = far;
                        best = s;
                    }
                }
                if (best == null)
                    continue;
                Vector3 side = Flat(h.Home - best.Centre);
                side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.forward;
                goal = best.Centre + side * Mathf.Max(best.Reach, 0.7f);
                goal.y = h.Home.y;
                Vector3 way = goal - from;
                if (way.magnitude < 0.3f)
                    return true;
                // Reason: a picture that slides through a wall or a counter is worse than one that stays.
                RaycastHit hit;
                if (!Physics.SphereCast(from, 0.2f, way.normalized, out hit, Mathf.Max(0f, way.magnitude - 0.2f)) || hit.transform == h.Npc.transform)
                    return true;
            }
            return false;
        }

        // Someone else is at this work place, or on the way to it.
        static bool Taken(Hand me, Vector3 centre)
        {
            foreach (Hand o in hands)
                if (o != me && o.At >= 0 && o.Reached + (o.Walking ? 1 : 0) > 0 && Flat(o.Goal - centre).magnitude < 1.6f)
                    return true;
            return false;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>The picture test: who in this room is working, at what, and whether anyone reached a work place.</summary>
        public static string Status()
        {
            int reached = 0;
            string list = "";
            foreach (Hand h in hands)
            {
                reached += h.Reached;
                if (list.Length < 500)
                    list += h.Who.Name + " (" + h.Who.Occupation + "): " + (h.Verb.Length > 0 ? h.Verb : "waiting") + (h.Walking ? " [on the way]" : "") +
                            ", moved " + Flat(h.Npc != null ? h.Npc.transform.position - h.Home : Vector3.zero).magnitude.ToString("0.0") + " m; ";
            }
            return looked + " work places=" + spotsHere + " workers=" + hands.Count + " steps reached=" + reached + " | " + list;
        }
    }
}
