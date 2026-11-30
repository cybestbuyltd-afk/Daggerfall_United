// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Launches game or startup scene based on path validation.
    /// </summary>
    public class SceneControl : MonoBehaviour
    {
        public const int StartupSceneIndex = 0;
        public const int GameSceneIndex = 1;
        public GameObject defaultSky = null;

        void Start()
        {
            // Resolution
            // Reason: "-windowed" keeps a small window whatever the settings say, so a test run does not take
            // the whole screen; "-uishot" (see LaunchUiShot) saves pictures of the Additionals pages and quits.
            if (HasLaunchArg("-windowed"))
            {
                Screen.SetResolution(1280, 720, false);
            }
            else if (DaggerfallUnity.Settings.ExclusiveFullscreen && DaggerfallUnity.Settings.Fullscreen)
            {
                Screen.SetResolution(
                    DaggerfallUnity.Settings.ResolutionWidth,
                    DaggerfallUnity.Settings.ResolutionHeight,
                    FullScreenMode.ExclusiveFullScreen);
            }
            else
            {
                Screen.SetResolution(
                    DaggerfallUnity.Settings.ResolutionWidth,
                    DaggerfallUnity.Settings.ResolutionHeight,
                    DaggerfallUnity.Settings.Fullscreen);
            }

            // Check arena2 path is validated OK, otherwise start game setup
            // Reason: "-skipsetup" goes straight to the main menu even when the options screen is set to show,
            // so the game can be started unattended (test runs that are checked by reading Player.log).
            bool showOptions = DaggerfallUnity.Settings.ShowOptionsAtStart && !HasLaunchArg("-skipsetup");
            if (!DaggerfallUnity.Instance.IsPathValidated || showOptions || Input.anyKey)
            {
                // Enable sky for test models
                if (defaultSky != null)
                    defaultSky.SetActive(true);

                // Post message to launch game setup
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiSetupGameWizard);

                if (HasLaunchArg(LaunchUiShot.Switch))
                    gameObject.AddComponent<LaunchUiShot>();
            }
            else
            {
                SceneManager.LoadScene(GameSceneIndex);
            }
        }

        /// <summary>
        /// True when the game was started with the given command line switch (e.g. "-skipsetup").
        /// </summary>
        public static bool HasLaunchArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The word that follows a command line switch (e.g. "14" for "-loadsave 14"), or null when the switch
        /// is not there or nothing follows it.
        /// </summary>
        public static string LaunchArgValue(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }

        //if scenes not in build menu, not guarenteed to be correct!
        public static int GetCurrentSceneIndex()
        {
            int index = SceneManager.GetActiveScene().buildIndex;
            DaggerfallUnity.LogMessage("scene index = " + index, false);
            return index;
        }

        public static bool StartupSceneLoaded()
        {
            return GetCurrentSceneIndex() == StartupSceneIndex;
        }

        public static bool GameSceneLoaded()
        {
            return GetCurrentSceneIndex() == GameSceneIndex;
        }


    }
}
