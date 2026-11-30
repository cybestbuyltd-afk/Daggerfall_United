// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Keeps camera-facing sprites from mods that don't derive from Daggerfall's billboard classes
//                  (those are handled in Billboard/MobileUnit/MobilePersonAsset) still when the head turns.
//

using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRBillboardFixer : MonoBehaviour
    {
        // Mod components that rotate their object along camera facing every frame
        static readonly string[] typeNames =
        {
            "RMBCropBillboardBatch+FaceCamera",     // RMB Resource Pack crop fields
        };
        const float rescanInterval = 2f;

        readonly List<Type> types = new List<Type>();
        readonly List<Transform> targets = new List<Transform>();
        int scannedAssemblyCount = -1;
        float nextScan;
        VRCameraRig rig;

        void Update()
        {
            if (rig != VRCameraRig.Instance)
            {
                if (rig)
                    rig.PoseApplied -= CorrectTargets;
                rig = VRCameraRig.Instance;
                if (rig)
                    rig.PoseApplied += CorrectTargets;
            }

            if (Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + rescanInterval;
            ResolveTypes();
            targets.Clear();
            foreach (Type type in types)
            {
                foreach (UnityEngine.Object found in FindObjectsOfType(type))
                    targets.Add(((Component)found).transform);
            }
        }

        void OnDestroy()
        {
            if (rig)
                rig.PoseApplied -= CorrectTargets;
        }

        /// <summary>Runs after each camera pose, including just before rendering, so the mods' own rotation is already done.</summary>
        void CorrectTargets()
        {
            foreach (Transform target in targets)
            {
                if (target)
                    BillboardFacing.CorrectFacing(target, false);
            }
        }

        void ResolveTypes()
        {
            // Reason: mod assemblies load after startup; look again only when new ones appear
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            if (assemblies.Length == scannedAssemblyCount)
                return;
            scannedAssemblyCount = assemblies.Length;
            types.Clear();
            foreach (var assembly in assemblies)
            {
                foreach (string name in typeNames)
                {
                    Type type = assembly.GetType(name, false);
                    if (type != null && typeof(Component).IsAssignableFrom(type))
                        types.Add(type);
                }
            }
        }
    }
}
