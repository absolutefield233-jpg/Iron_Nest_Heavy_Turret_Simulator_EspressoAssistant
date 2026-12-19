using System;
using Il2Cpp;
using EspressoAssistant;
using UnityEngine;
using UnityEngine.InputSystem;

// Independent state-machine checks. A test starting with a broken machine
// suppresses the machine's own tick until the invalid sensor is repaired.
static class Edge
{
    private const float DT = 1f/60;
    static EspressoAssistantMod mod;
    static EspressoBrewingController m;
    static int passed, total;

    static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    static void Case(string name, Action test)
    {
        total++;
        Resources.Searches = 0;
        m = Resources.machine = new EspressoBrewingController(3, false);
        Application.isFocused = true;
        Time.frameCount = 0;
        Time.time = Time.realtimeSinceStartup = 0;
        mod = new EspressoAssistantMod();
        mod.OnInitializeMelon();
        mod.OnSceneWasLoaded(0, "test");
        try
        {
            test();
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception e)
        {
            Console.WriteLine($"FAIL {name}: {e.Message} ({mod.LoggerInstance.LastWarning})");
        }
    }

    static void Frame(bool press = false, float dt = DT, bool tick = true)
    {
        Time.deltaTime = dt;
        Time.unscaledDeltaTime = dt == 0 ? DT : dt;
        Keyboard.current.wasPressedThisFrame = press;
        mod.OnUpdate();
        Time.time += dt;
        Time.realtimeSinceStartup += Time.unscaledDeltaTime;
        if (tick) m.Update();
        mod.OnLateUpdate();
        if (Time.frameCount % 11 == 0) mod.OnGUI();
        Time.frameCount++;
    }

    static void Frames(int n, float dt = DT, bool tick = true)
    {
        for (int i = 0; i < n; i++) Frame(false, dt, tick);
    }

    static void BeginBrew()
    {
        Frame(true);
        for (int i = 0; i < 1600 && m.BrewElapsedSeconds < 1; i++) Frame();
        Check(m.CurrentState == EspressoBrewingController.BrewState.Brewing, "brew never began");
    }

    static void Restored()
    {
        Check(m.temperatureDial.clampCenterValue == 55 && m.pressureDial.clampCenterValue == 7.5f, "dial centers changed");
    }

    static void Complete(float minimum = 99)
    {
        Frames(2400);
        Check(m._loadedCup.IsInitialised && m.brewButton.Clicks == 2, $"shots invalid, clicks = {m.brewButton.Clicks}");
        Check(m._loadedCup.Quality >= minimum, $"quality {m._loadedCup.Quality:F4}");
        Restored();
    }

    public static void RunAll()
    {
        Case("idle: no scene scans", () => {
            Frames(90);
            Check(Resources.Searches == 0, $"{Resources.Searches} scans");
        });
        Case("missing cup", () => {
            m.cupSlot.HasItem = false;
            Frame(true); Frames(30);
            Check(m.brewButton.Clicks == 0, "clicked");
            Restored();
        });
        Case("reject full cup", () => {
            m._loadedCup.IsInitialised = true;
            Frame(true); Frames(1800);
            Check(m.brewButton.Clicks == 0, "started with full cup");
            Restored();
        });
        Case("hotkey when paused", () => {
            Frame(true, 0); Frames(1800);
            Check(m.brewButton.Clicks == 0, "queued while paused");
            Restored();
        });
        Case("missing grounds", () => {
            m.groundsSlot.HasItem = false;
            Frame(true); Frames(30);
            Check(m.brewButton.Clicks == 0, "clicked");
            Restored();
        });
        Case("repeated hotkey during both stages", () => {
            Frame(true); Frames(80); Frame(true); Frames(15); Frame(true);
            for (int i=0; i < 1600 && m.BrewElapsedSeconds < 1; i++) Frame();
            Frame(true);
            Complete();
        });
        Case("zero delta, warmup and brewing", () => {
            Frame(true); Frames(70); Frames(500, 0);
            for (int i=0; i < 1600 && m.BrewElapsedSeconds < 1; i++) Frame();
            float at = m.BrewElapsedSeconds;
            Frames(500, 0);
            Check(at == m.BrewElapsedSeconds && at >= 1, "clock moved");
            Complete();
        });
        Case("dt=0 never starts a shot or adjusts a dial", () => {
            Frame(true); Frames(65);
            float u = m.temperatureDial.accumulatedValue, v = m.pressureDial.accumulatedValue;
            m.simTemperature += 2f; m.simPressure -= 1f;
            Frames(240, 0);
            Check(m.temperatureDial.accumulatedValue == u && m.pressureDial.accumulatedValue == v &&
                m.brewButton.Clicks == 0, "machine was operated while paused");
            Complete();
        });
        Case("no hotkey start in background", () => {
            Application.isFocused = false;
            Frame(true);
            Frames(100);
            Application.isFocused = true;
            Frames(1800);
            Check(m.brewButton.Clicks == 0, "started from a background hotkey");
            Restored();
        });
        Case("background warmup waits for focus to brew", () => {
            Frame(true); Frames(50);
            Application.isFocused = false;
            Frames(900);
            Check(m.brewButton.Clicks == 0, "started brew before refocus");
            Application.isFocused = true;
            Complete();
        });
        Case("paused background", () => {
            BeginBrew();
            Application.isFocused = false;
            Frames(2100, 0);
            Application.isFocused = true;
            Complete();
        });
        Case("camera loses focus with simulation still running", () => {
            BeginBrew();
            Application.isFocused = false;
            Frames(925);
            Application.isFocused = true;
            Complete();
        });
        Case("remove cup before brewing", () => {
            Frame(true); Frames(60); m.cupSlot.HasItem = false;
            Frames(1600);
            Check(m.brewButton.Clicks == 0, "clicked");
            Restored();
        });
        Case("remove cup during brewing", () => {
            BeginBrew();
            m.cupSlot.HasItem = false;
            Frames(10);
            Check(!m._loadedCup.IsInitialised && m.brewButton.Clicks == 2, $"clicks = {m.brewButton.Clicks}");
            Restored();
        });
        Case("game aborts to idle when grounds removed", () => {
            BeginBrew();
            m.groundsSlot.HasItem = false;
            m.CurrentState = EspressoBrewingController.BrewState.Idle;
            m.brewButton.isActive = false;
            Frames(10);
            Check(!m._loadedCup.IsInitialised && m.brewButton.Clicks == 1 && !m.brewButton._isHovered, $"clicks = {m.brewButton.Clicks}");
            Restored();
        });
        Case("no re-start after player stops early", () => {
            BeginBrew();
            m.brewButton.HandleClickDownFromManager(m.brewButton.interactable);
            Frames(80);
            Check(m._loadedCup.IsInitialised && m.brewButton.Clicks == 2, $"clicks = {m.brewButton.Clicks}");
            Restored();
        });
        Case("unresponsive lever", () => {
            m.brewButton.Click = null;
            Frame(true); Frames(2000);
            Check(m.brewButton.Clicks > 0 && m.brewButton.Clicks <= 3, $"{m.brewButton.Clicks} clicks");
            Restored();
        });
        Case("scene changed during warmup", () => {
            Frame(true); Frames(60);
            mod.OnSceneWasLoaded(1, "new");
            Frames(1800);
            Check(m.brewButton.Clicks == 0, "continued after scene change");
            Restored();
        });
        Case("unload mod during warmup", () => {
            Frame(true); Frames(60);
            mod.OnDeinitializeMelon();
            Restored();
        });
        Case("invalid pressure during warmup", () => {
            Frame(true); Frames(60); m.simPressure = float.NaN;
            Frame(false, DT, false);
            Check(float.IsFinite(m.pressureDial.accumulatedValue), "NaN output");
            Restored();
        });
        Case("invalid input scaling", () => {
            m.tempInputScale = 0;
            Frame(true);
            Frames(100);
            Check(m.brewButton.Clicks == 0, "clicked");
            Restored();
        });
        Case("machine disabled during warmup", () => {
            Frame(true); Frames(60); m.isActiveAndEnabled = false;
            Frames(10, DT, false);
            Check(m.brewButton.Clicks == 0, "clicked");
            Restored();
        });
        Case("unresponsive machine", () => {
            Frame(true); Frames(300, DT, false);
            Check(m.brewButton.Clicks == 0, "clicked");
            Restored();
        });
        Case("changed machine scales and targets", () => {
            m.tempInputScale = 23; m.pressureInputScale = 14;
            m.idealTemperature = 90; m.idealPressure = 8.2f;
            m.idealBrewSeconds = 9.7f;
            m.tempToPressureCoupling = .075f; m.pressureToTempCoupling = .04f;
            Frame(true);
            Complete();
        });
        Case("sustained 8 fps", () => {
            Frame(true, .125f); Frames(300, .125f);
            Check(m._loadedCup.IsInitialised && m._loadedCup.Quality > 99.5f, "slow preheat timeout");
            Check(!m.brewButton._isHovered, "left the lever highlighted");
            Restored();
        });
        Case("hover already active", () => {
            m.brewButton._isHovered = true;
            Frame(true); Complete();
            Check(m.brewButton._isHovered, "removed player hover");
        });
        Case("cup removed while paused", () => {
            BeginBrew();
            m.cupSlot.HasItem = false;
            Frames(30,0);
            Check(m.brewButton.Clicks == 1, "clicked while paused");
            Frames(10);
            Restored();
        });
        Case("unresponsive stop", () => {
            BeginBrew();
            m.brewButton.Click = null;
            Frames(1400);
            Check(m.brewButton.Clicks == 4 && mod.LoggerInstance.LastWarning.Contains("手动"), "stop failure");
            Restored();
        });
        foreach (float baseQuality in new []{.9f,.95f,1f})
        {
            Case($"coffee at {baseQuality:P0}", () => {
                m._loadedCan.baseQuality = baseQuality;
                Frame(true); Complete(baseQuality*100-.03f);
                Check(m._loadedCup.Quality <= baseQuality*100+.001f && m._loadedCan.baseQuality == baseQuality, "exceeded ceiling");
            });
        }
        Console.WriteLine($"{passed}/{total} state tests passed");
        Environment.ExitCode = passed == total ? 0 : 1;
    }
}
