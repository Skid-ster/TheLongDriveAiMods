using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DuckDisco;
using TLDLoader;
using UnityEngine;

internal static class Program
{
    private static int passed;
    private static int failed;

    private static int Main()
    {
        Run("Metadata and idempotent load", MetadataAndIdempotentLoad);
        Run("Config can run before OnLoad", ConfigBeforeOnLoad);
        Run("Fresh mod instances replace stale keybinds", FreshInstanceReplacesKeybinds);
        Run("F8 creates exactly eight ducks and reuses them", ToggleCreatesAndReusesDucks);
        Run("Party follows camera and survives scene camera changes", PartyFollowsCamera);
        Run("F9 creates horn and 28 confetti pieces", HonkCreatesAudioAndConfetti);
        Run("Repeated honks enforce the confetti cap", ConfettiIsCapped);
        Run("Confetti moves, expires, and is destroyed", ConfettiMovesAndExpires);
        Run("Unload cleans up and reload is safe", UnloadAndReload);
        Run("Audio failure does not break visual effects", AudioFailureDoesNotBreakVisuals);
        Run("Missing camera does not create confetti", MissingCameraDoesNotCreateConfetti);
        Run("SettingAPI rebinds both controls", SettingsApiRebindsControls);
        Run("Primitive colliders are disabled and destroyed", CollidersAreNotPhysicsHazards);

        Console.WriteLine();
        Console.WriteLine("Behavioral tests: " + passed + " passed, " + failed + " failed.");
        return failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        TestUnity.Reset();
        TestLoader.ResetForTests();
        try
        {
            test();
            passed++;
            Console.WriteLine("PASS: " + name);
        }
        catch (Exception exception)
        {
            failed++;
            Console.WriteLine("FAIL: " + name);
            Console.WriteLine("  " + exception.Message);
            Console.WriteLine("  " + exception.StackTrace);
        }
    }

    private static void MetadataAndIdempotentLoad()
    {
        DuckDiscoMod mod = NewMod();
        Equal("M_DuckDisco", mod.ID, "ID");
        Equal("Duck Disco", mod.Name, "Name");
        Equal("TheLongDriveAiMods", mod.Author, "Author");
        Equal("1.0.0", mod.Version, "Version");
        Check(mod.LoadInMenu, "LoadInMenu must be enabled");
        Check(mod.LoadInDB, "LoadInDB must be enabled");
        Check(!mod.UseAssetsFolder, "The mod must not require an assets folder");
        Check(!mod.UseHarmony, "The mod must not require Harmony patches");
        Equal(2, TestLoader.KeybindCount, "OnLoad must register exactly two keybinds");
        Equal(KeyCode.F8, TestLoader.KeyFor("M_DuckDisco.Toggle"), "F8 default");
        Equal(KeyCode.F9, TestLoader.KeyFor("M_DuckDisco.Honk"), "F9 default");

        GameObject firstRoot = PrivateField<GameObject>(mod, "duckRoot");
        Check(firstRoot != null, "Duck root was not created");
        mod.OnLoad();
        mod.Update();
        Equal(2, TestLoader.KeybindCount, "Repeated load must not duplicate keybinds");
        Check(ReferenceEquals(firstRoot, PrivateField<GameObject>(mod, "duckRoot")),
            "Repeated load must reuse the duck root");
        Equal(0, Ducks(mod).Count, "Ducks must not be created until F8 is pressed");
    }

    private static void ConfigBeforeOnLoad()
    {
        DuckDiscoMod mod = new DuckDiscoMod();
        mod.Config();
        Equal(2, TestLoader.KeybindCount, "Config must initialize keybinds before OnLoad");
        Equal(1, SettingAPI.ConstructCount, "Config must create Settings API");
        mod.OnLoad();
        Check(PrivateField<GameObject>(mod, "duckRoot") != null,
            "OnLoad must still create roots after Config");
        Equal(2, TestLoader.KeybindCount, "Config followed by OnLoad must not duplicate keybinds");
    }

    private static void FreshInstanceReplacesKeybinds()
    {
        NewMod();
        DuckDiscoMod second = new DuckDiscoMod();
        second.OnLoad();
        Equal(2, TestLoader.KeybindCount,
            "A fresh mod instance must replace, not duplicate, stale keybinds");
        Equal(KeyCode.F8, TestLoader.KeyFor("M_DuckDisco.Toggle"), "Fresh-instance F8 default");
        Equal(KeyCode.F9, TestLoader.KeyFor("M_DuckDisco.Honk"), "Fresh-instance F9 default");
    }

    private static void ToggleCreatesAndReusesDucks()
    {
        DuckDiscoMod mod = NewMod();
        GameObject cameraObject = TestUnity.CreateCamera(
            new Vector3(10f, 20f, 30f), Quaternion.Euler(0f, 90f, 0f));
        Press(mod, KeyCode.F8);

        GameObject root = PrivateField<GameObject>(mod, "duckRoot");
        Check(root.activeSelf, "F8 must activate the duck root");
        Equal(8, Ducks(mod).Count, "F8 must create exactly eight ducks");
        foreach (GameObject duck in Ducks(mod))
        {
            Equal(6, duck.transform.Children.Count, "Each duck must have six primitive parts");
        }

        Vector3 firstPosition = ((GameObject)Ducks(mod)[0]).transform.localPosition;
        Time.time += 0.25f;
        mod.Update();
        Check(firstPosition != ((GameObject)Ducks(mod)[0]).transform.localPosition,
            "Ducks must animate as time advances");

        Press(mod, KeyCode.F8);
        Check(!root.activeSelf, "Second F8 must deactivate the duck root");
        Press(mod, KeyCode.F8);
        Equal(8, Ducks(mod).Count, "Re-enabling must not duplicate ducks");
        Check(root.activeSelf, "Re-enabled duck root must be active");
    }

    private static void PartyFollowsCamera()
    {
        DuckDiscoMod mod = NewMod();
        GameObject cameraObject = TestUnity.CreateCamera(
            new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 0f, 0f));
        Press(mod, KeyCode.F8);
        GameObject root = PrivateField<GameObject>(mod, "duckRoot");

        cameraObject.transform.position = new Vector3(7f, 8f, 9f);
        cameraObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        mod.Update();
        Vector3 expected = cameraObject.transform.position + cameraObject.transform.forward * 4f;
        VectorNear(expected, root.transform.position, "Duck root must stay four metres in front of the camera");
        Check(root.transform.rotation.EulerAngles == cameraObject.transform.rotation.EulerAngles,
            "Duck root must inherit camera rotation");

        Camera.main = null;
        UnityEngine.Object.Destroy(cameraObject);
        mod.Update();
        Check(!root.activeSelf, "A scene without a camera must hide the party");

        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        mod.Update();
        Check(root.activeSelf, "A replacement camera must restore the party");
        Equal(8, Ducks(mod).Count, "Camera changes must not duplicate ducks");
    }

    private static void HonkCreatesAudioAndConfetti()
    {
        DuckDiscoMod mod = NewMod();
        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        Press(mod, KeyCode.F9);

        Equal(28, Confetti(mod).Count, "One honk must create 28 confetti pieces");
        AudioSource source = PrivateField<AudioSource>(mod, "audioSource");
        AudioClip clip = PrivateField<AudioClip>(mod, "hornClip");
        Equal(1, source.PlayOneShotCount, "One honk must play one sound");
        Check(ReferenceEquals(clip, source.LastClip), "The generated horn must be played");
        Equal(15435, clip.Samples.Length, "Horn sample count must match 0.7 seconds at 22050 Hz");
        Equal(1, clip.channels, "Horn must be mono");
        Equal(22050, clip.frequency, "Horn sample rate");
        Check(!clip.stream, "Horn must be an in-memory clip");
        Check(ContainsNonZero(clip.Samples), "Horn samples must not be silent");
        Check(!source.playOnAwake && !source.loop, "Audio source must not autoplay or loop");
        Near(0.35f, source.volume, "Audio volume");
    }

    private static void ConfettiIsCapped()
    {
        DuckDiscoMod mod = NewMod();
        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        for (int i = 0; i < 8; i++)
        {
            Press(mod, KeyCode.F9);
            Equal(Math.Min(28 * (i + 1), 196), Confetti(mod).Count,
                "Confetti count after burst " + (i + 1));
        }

        int destroyedPieces = 0;
        foreach (UnityEngine.Object obj in TestUnity.AllObjects())
        {
            GameObject gameObject = obj as GameObject;
            if (!ReferenceEquals(gameObject, null)
                && gameObject.name == "DuckDisco_Confetti"
                && gameObject.IsDestroyed)
            {
                destroyedPieces++;
            }
        }
        Check(destroyedPieces >= 28, "Overflow must destroy the oldest confetti pieces; destroyed=" + destroyedPieces);
    }

    private static void ConfettiMovesAndExpires()
    {
        DuckDiscoMod mod = NewMod();
        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        Press(mod, KeyCode.F9);
        object piece = Confetti(mod)[0];
        GameObject pieceObject = (GameObject)piece.GetType().GetField("GameObject").GetValue(piece);
        Vector3 before = pieceObject.transform.position;

        Time.deltaTime = 0.1f;
        mod.Update();
        Check(before != pieceObject.transform.position, "Confetti must move under gravity and velocity");

        Time.deltaTime = 5f;
        mod.Update();
        Equal(0, Confetti(mod).Count, "Confetti must expire after its lifetime");
        Check(pieceObject.IsDestroyed, "Expired confetti object must be destroyed");
    }

    private static void UnloadAndReload()
    {
        DuckDiscoMod mod = NewMod();
        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        Press(mod, KeyCode.F8);
        Press(mod, KeyCode.F9);
        GameObject oldDuckRoot = PrivateField<GameObject>(mod, "duckRoot");
        GameObject oldConfettiRoot = PrivateField<GameObject>(mod, "confettiRoot");
        AudioClip oldClip = PrivateField<AudioClip>(mod, "hornClip");

        mod.OnUnload();
        Check(oldDuckRoot.IsDestroyed, "Unload must destroy the duck root");
        Check(oldConfettiRoot.IsDestroyed, "Unload must destroy the confetti root");
        Check(oldClip.IsDestroyed, "Unload must destroy the generated audio clip");
        Equal(0, Ducks(mod).Count, "Unload must clear duck references");
        Equal(0, Confetti(mod).Count, "Unload must clear confetti references");
        mod.OnUnload();

        mod.OnLoad();
        Check(!ReferenceEquals(oldDuckRoot, PrivateField<GameObject>(mod, "duckRoot")),
            "Reload must create a fresh root after unload");
        Equal(2, TestLoader.KeybindCount, "Reload must not duplicate keybinds");
    }

    private static void AudioFailureDoesNotBreakVisuals()
    {
        AudioClip.ThrowOnCreateForTests = true;
        DuckDiscoMod mod = NewMod();
        Equal(1, AudioClip.CreateAttemptsForTests, "Audio initialization must be attempted once");
        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        Press(mod, KeyCode.F8);
        Equal(8, Ducks(mod).Count, "Visual ducks must work without audio");
        Press(mod, KeyCode.F9);
        Equal(28, Confetti(mod).Count, "Confetti must work without audio");
        Equal(0, PrivateField<AudioSource>(mod, "audioSource").PlayOneShotCount,
            "No sound should be reported after audio initialization fails");
        mod.Update();
        mod.Update();
        Equal(1, AudioClip.CreateAttemptsForTests, "Audio failure must not retry every frame");
    }

    private static void MissingCameraDoesNotCreateConfetti()
    {
        DuckDiscoMod mod = NewMod();
        Press(mod, KeyCode.F9);
        Equal(0, Confetti(mod).Count, "Confetti requires an active camera");
        Equal(1, PrivateField<AudioSource>(mod, "audioSource").PlayOneShotCount,
            "Honk should remain independent of confetti creation");
    }

    private static void SettingsApiRebindsControls()
    {
        DuckDiscoMod mod = NewMod();
        SettingAPI.OverrideKeyForTest("Duck party", KeyCode.F10);
        SettingAPI.OverrideKeyForTest("Honk and confetti", KeyCode.F11);
        mod.Config();
        Equal(1, SettingAPI.ConstructCount, "Settings API must be reused");
        Equal(2, SettingAPI.CallCount, "Both controls must use SettingAPI");
        Equal(KeyCode.F10, TestLoader.KeyFor("M_DuckDisco.Toggle"), "Rebound F8 key");
        Equal(KeyCode.F11, TestLoader.KeyFor("M_DuckDisco.Honk"), "Rebound F9 key");

        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        Press(mod, KeyCode.F10);
        Check(PrivateField<GameObject>(mod, "duckRoot").activeSelf,
            "The rebound toggle key must work");
        Press(mod, KeyCode.F11);
        Equal(28, Confetti(mod).Count, "The rebound honk key must work");
        mod.Config();
        Equal(1, SettingAPI.ConstructCount, "Repeated Config must reuse Settings API");
        Equal(4, SettingAPI.CallCount, "Repeated Config must render both settings again");
    }

    private static void CollidersAreNotPhysicsHazards()
    {
        DuckDiscoMod mod = NewMod();
        TestUnity.CreateCamera(Vector3.zero, Quaternion.identity);
        Press(mod, KeyCode.F8);
        Press(mod, KeyCode.F9);
        int checkedColliders = 0;
        foreach (UnityEngine.Object obj in TestUnity.AllObjects())
        {
            Collider collider = obj as Collider;
            if (!ReferenceEquals(collider, null))
            {
                checkedColliders++;
                Check(!collider.enabled, "A decorative collider was left enabled");
                Check(collider.IsDestroyed, "A decorative collider was not destroyed");
            }
        }
        Check(checkedColliders >= 76, "Expected duck and confetti colliders to be checked; checked=" + checkedColliders);
    }

    private static DuckDiscoMod NewMod()
    {
        DuckDiscoMod mod = new DuckDiscoMod();
        mod.OnLoad();
        return mod;
    }

    private static void Press(DuckDiscoMod mod, KeyCode key)
    {
        Input.ClearForTests();
        Input.SetKeyDownForTests(key, true);
        mod.Update();
        Input.SetKeyDownForTests(key, false);
    }

    private static IList Ducks(DuckDiscoMod mod)
    {
        return (IList)PrivateField<object>(mod, "ducks");
    }

    private static IList Confetti(DuckDiscoMod mod)
    {
        return (IList)PrivateField<object>(mod, "confetti");
    }

    private static T PrivateField<T>(object instance, string name)
    {
        FieldInfo field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new InvalidOperationException("Missing field: " + name);
        }
        return (T)field.GetValue(instance);
    }

    private static bool ContainsNonZero(float[] samples)
    {
        foreach (float sample in samples)
        {
            if (Math.Abs(sample) > 0.0001f)
            {
                return true;
            }
        }
        return false;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(message + ": expected " + expected + ", got " + actual);
        }
    }

    private static void Near(float expected, float actual, string message)
    {
        if (Math.Abs(expected - actual) > 0.0001f)
        {
            throw new InvalidOperationException(message + ": expected " + expected + ", got " + actual);
        }
    }

    private static void VectorNear(Vector3 expected, Vector3 actual, string message)
    {
        Near(expected.x, actual.x, message + " (x)");
        Near(expected.y, actual.y, message + " (y)");
        Near(expected.z, actual.z, message + " (z)");
    }
}
