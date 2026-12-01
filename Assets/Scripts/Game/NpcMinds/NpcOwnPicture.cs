// NPC Minds - keeps a fighter drawn as the person they are (Request M, with NpcFighterLook).
// Reason: the game's own rule for invisibility (EntityConcealmentBehaviour.Update) switches the enemy's sprite back
// on in every frame, so switching it off once lasts one frame - seen in a picture of a test run, where the warrior
// stood behind the townsperson. This runs after every Update and has the last word before the frame is drawn.
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public class NpcOwnPicture : MonoBehaviour
    {
        /// <summary>The class enemy's own sprite - never drawn while the person's picture stands for it.</summary>
        public MeshRenderer Enemy;
        /// <summary>The person's own picture.</summary>
        public MeshRenderer Own;

        DaggerfallEntityBehaviour entity;

        void Start()
        {
            entity = GetComponent<DaggerfallEntityBehaviour>();
        }

        void LateUpdate()
        {
            if (Enemy != null && Enemy.enabled)
                Enemy.enabled = false;
            if (Own == null)
                return;
            // Reason: a fighter under an invisibility spell is not seen - their own picture obeys that like the sprite did.
            bool hidden = entity != null && entity.Entity != null && entity.Entity.IsMagicallyConcealed;
            if (Own.enabled == hidden)
                Own.enabled = !hidden;
        }
    }
}
