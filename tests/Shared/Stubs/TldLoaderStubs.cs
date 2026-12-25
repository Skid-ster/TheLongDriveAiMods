using System;
using System.Collections.Generic;
using UnityEngine;

// These are shared test doubles, not replacements for the game's loader.
// Production compilation separately checks each mod against libs/TLDLoader.dll.
// Extend these doubles only with APIs needed by the tests.
namespace TLDLoader
{
    public class Mod
    {
        public virtual string ID { get { return string.Empty; } }
        public virtual string Name { get { return string.Empty; } }
        public virtual string Author { get { return string.Empty; } }
        public virtual string Version { get { return string.Empty; } }
        public virtual bool LoadInMenu { get { return false; } }
        public virtual bool LoadInDB { get { return false; } }
        public virtual bool UseAssetsFolder { get { return false; } }
        public virtual bool UseHarmony { get { return false; } }
        public virtual void OnLoad() { }
        public virtual void OnUnload() { }
        public virtual void Config() { }
        public virtual void Update() { }
    }

    public sealed class SettingAPI
    {
        private static readonly Dictionary<string, KeyCode> overrides =
            new Dictionary<string, KeyCode>();
        private static readonly List<string> calls = new List<string>();
        private static int constructCount;
        private readonly Mod mod;

        public SettingAPI(Mod mod)
        {
            this.mod = mod;
            constructCount++;
        }

        public static int ConstructCount
        {
            get { return constructCount; }
        }

        public static int CallCount
        {
            get { return calls.Count; }
        }

        public KeyCode GUIKeyBinding(KeyCode key, string name, int posx, int posy)
        {
            calls.Add(name + ":" + posx + ":" + posy);
            KeyCode overridden;
            if (overrides.TryGetValue(name, out overridden))
            {
                return overridden;
            }

            return key;
        }

        public static void OverrideKeyForTest(string name, KeyCode key)
        {
            overrides[name] = key;
        }

        public static void ResetForTests()
        {
            overrides.Clear();
            calls.Clear();
            constructCount = 0;
        }
    }

#pragma warning disable CS0618
    [Obsolete("Use SettingsAPI", false)]
    public class Keybind
    {
        public static List<Keybind> Keybinds = new List<Keybind>();
        public static List<Keybind> DefaultKeybinds = new List<Keybind>();

        public string ID { get; set; }
        public string Name { get; set; }
        public KeyCode Key { get; set; }
        public KeyCode Modifier { get; set; }
        public Mod Mod { get; set; }

        public Keybind(string id, string name, KeyCode key)
        {
            ID = id;
            Name = name;
            Key = key;
            Modifier = KeyCode.None;
        }

        public static void Add(Mod mod, Keybind key)
        {
            key.Mod = mod;
            Keybinds.Add(key);
            DefaultKeybinds.Add(new Keybind(key.ID, key.Name, key.Key, key.Modifier)
            {
                Mod = mod
            });
        }

        public bool GetKeybindDown()
        {
            if (Modifier != KeyCode.None && !Input.GetKey(Modifier))
            {
                return false;
            }

            return Input.GetKeyDown(Key);
        }

        public Keybind(string id, string name, KeyCode key, KeyCode modifier)
            : this(id, name, key)
        {
            Modifier = modifier;
        }
    }
#pragma warning restore CS0618

    public static class TestLoader
    {
        public static int KeybindCount
        {
            get
            {
#pragma warning disable CS0618
                return Keybind.Keybinds.Count;
#pragma warning restore CS0618
            }
        }

        public static KeyCode KeyFor(string id)
        {
#pragma warning disable CS0618
            foreach (Keybind keybind in Keybind.Keybinds)
            {
                if (keybind.ID == id)
                {
                    return keybind.Key;
                }
            }
#pragma warning restore CS0618
            throw new InvalidOperationException("Keybind not found: " + id);
        }

        public static void ResetForTests()
        {
#pragma warning disable CS0618
            Keybind.Keybinds.Clear();
            Keybind.DefaultKeybinds.Clear();
#pragma warning restore CS0618
            SettingAPI.ResetForTests();
            Input.ClearForTests();
        }
    }
}
