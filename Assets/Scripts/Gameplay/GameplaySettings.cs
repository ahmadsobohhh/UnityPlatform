using System;
using UnityEngine;

namespace ImagineQuest.Gameplay
{
    public enum GameDifficulty { Easy = 0, Normal = 1, Hard = 2 }

    public enum CameraPerspective { FirstPerson = 0, ThirdPerson = 1 }

    /// <summary>
    /// Player-facing options shared by every quest scene. Values persist per device in PlayerPrefs.
    /// Listen to <see cref="Changed"/> to apply a value the moment the player moves a slider.
    /// </summary>
    public static class GameplaySettings
    {
        private const string Prefix = "ImagineQuest.Settings.";

        public const float MinSensitivity = .02f, MaxSensitivity = .30f, DefaultSensitivity = .095f;
        public const float MinFov = 50f, MaxFov = 100f;
        public const float DefaultFirstPersonFov = 78f, DefaultThirdPersonFov = 58f;
        public const float MinCrosshair = 1f, MaxCrosshair = 3f, DefaultCrosshair = 1.8f;

        public static event Action Changed;

        // PlayerPrefs reads are cached because controllers query settings every frame.
        private static readonly System.Collections.Generic.Dictionary<string, float> cache =
            new System.Collections.Generic.Dictionary<string, float>();

        // Automated test runs always use defaults, so a player's saved view or difficulty can't change results.
        private static readonly bool UseDefaults = Environment.GetEnvironmentVariable("IMAGINEQUEST_OFFLINE_TESTS") == "1";

        private static float Read(string key, float fallback)
        {
            if (UseDefaults) return fallback;
            if (!cache.TryGetValue(key, out var value))
                cache[key] = value = PlayerPrefs.GetFloat(Prefix + key, fallback);
            return value;
        }

        private static int ReadInt(string key, int fallback)
        {
            if (UseDefaults) return fallback;
            if (!cache.TryGetValue(key, out var value))
                cache[key] = value = PlayerPrefs.GetInt(Prefix + key, fallback);
            return (int)value;
        }

        public static float MouseSensitivity
        {
            get => Mathf.Clamp(Read("Sensitivity", DefaultSensitivity), MinSensitivity, MaxSensitivity);
            set => Save("Sensitivity", Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
        }

        public static float FirstPersonFov
        {
            get => Mathf.Clamp(Read("FovFirst", DefaultFirstPersonFov), MinFov, MaxFov);
            set => Save("FovFirst", Mathf.Clamp(value, MinFov, MaxFov));
        }

        public static float ThirdPersonFov
        {
            get => Mathf.Clamp(Read("FovThird", DefaultThirdPersonFov), MinFov, MaxFov);
            set => Save("FovThird", Mathf.Clamp(value, MinFov, MaxFov));
        }

        /// <summary>The field of view for the currently selected perspective.</summary>
        public static float ActiveFov => Perspective == CameraPerspective.ThirdPerson ? ThirdPersonFov : FirstPersonFov;

        public static float CrosshairScale
        {
            get => Mathf.Clamp(Read("Crosshair", DefaultCrosshair), MinCrosshair, MaxCrosshair);
            set => Save("Crosshair", Mathf.Clamp(value, MinCrosshair, MaxCrosshair));
        }

        public static CameraPerspective Perspective
        {
            get => (CameraPerspective)Mathf.Clamp(ReadInt("Perspective", 0), 0, 1);
            set => SaveInt("Perspective", (int)value);
        }

        public static GameDifficulty Difficulty
        {
            get => (GameDifficulty)Mathf.Clamp(ReadInt("Difficulty", 1), 0, 2);
            set => SaveInt("Difficulty", (int)value);
        }

        public static bool InvertY
        {
            get => ReadInt("InvertY", 0) == 1;
            set => SaveInt("InvertY", value ? 1 : 0);
        }

        // Difficulty tuning shared by combat and HUD code.
        public static float EnemyDamageScale => Difficulty == GameDifficulty.Easy ? .6f : Difficulty == GameDifficulty.Hard ? 1.4f : 1f;
        public static float EnemyHealthScale => Difficulty == GameDifficulty.Easy ? .75f : Difficulty == GameDifficulty.Hard ? 1.3f : 1f;
        public static int StartingHealingPotions => Difficulty == GameDifficulty.Easy ? 3 : Difficulty == GameDifficulty.Hard ? 1 : 2;

        public static string DifficultyLabel(GameDifficulty difficulty) =>
            difficulty == GameDifficulty.Easy ? "Easy" : difficulty == GameDifficulty.Hard ? "Hard" : "Normal";

        /// <summary>Writes pending changes to disk (called when the settings screen closes).</summary>
        public static void Flush() => PlayerPrefs.Save();

        public static void ResetToDefaults()
        {
            foreach (var key in new[] { "Sensitivity", "FovFirst", "FovThird", "Crosshair", "Perspective", "Difficulty", "InvertY" })
                PlayerPrefs.DeleteKey(Prefix + key);
            cache.Clear();
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void Save(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, value);
            cache[key] = value;
            Changed?.Invoke();
        }

        private static void SaveInt(string key, int value)
        {
            PlayerPrefs.SetInt(Prefix + key, value);
            cache[key] = value;
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
