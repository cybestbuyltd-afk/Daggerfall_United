// NPC Minds - the in-game help window (J > Help) and a one-time hint telling new players where it is.
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    public static class NpcHelp
    {
        /// <summary>Once per character: where the journal, story book and help are.</summary>
        public static void Hint()
        {
            WorldState w = NpcWorldStore.World;
            if (w.HelpSeen)
                return;
            w.HelpSeen = true;
            NpcWorldStore.MarkDirty();
            NpcHud.Say("NPC Minds: press " + NpcMindsConfig.Settings.JournalKey +
                                    " for your journal, your story book and Help - what you can do in this world.", 8f);
        }
    }

    public class NpcHelpWindow : NpcMenuWindow
    {
        public NpcHelpWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous) : base(uiManager, previous)
        {
        }

        protected override void Build()
        {
            Heading("HELP - WHAT YOU CAN DO", null);
            for (int i = 0; i < NpcHelpText.Topics.Length; i++)
            {
                int topic = i;
                Row(NpcHelpText.Topics[i], () => Read(NpcHelpText.Topics[topic], NpcHelpText.Topic(topic)));
            }
        }
    }
}
