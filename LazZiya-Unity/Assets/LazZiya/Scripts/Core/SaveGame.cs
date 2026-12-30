using System;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Progress stored after every finished mission.</summary>
    [Serializable]
    public sealed class SaveGame
    {
        const string Key = "lazziya";

        public int missions;
        public int money;
        public int tommyMagazine;
        public int tommyReserve;
        public int revolverMagazine;
        public int revolverReserve;

        public void Store()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        /// <summary>Returns null when there is no usable save.</summary>
        public static SaveGame Load()
        {
            string text = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var save = JsonUtility.FromJson<SaveGame>(text);
                return save != null && save.missions > 0 ? save : null;
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning("Kayıt okunamadı: " + e.Message);
                return null;
            }
        }
    }
}
