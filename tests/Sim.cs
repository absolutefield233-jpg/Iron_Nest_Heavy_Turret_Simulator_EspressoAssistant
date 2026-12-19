using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Il2Cpp;
using EspressoAssistant;
using UnityEngine;
using UnityEngine.InputSystem;

class Sim
{
    static bool machineFirst;
    record Row(int FPS, string Mode, bool Hot, int Seed, bool OK, float Score, float Temp, float Press, float Timing,
        double MAET, double MAEP, float PeakT, float PeakP, float Warm, float StopErrorMs, int Searches);

    static Row Run(int fps, string mode, bool hot, int seed, float noise, bool trace)
    {
        var machine = Resources.machine = new EspressoBrewingController(seed, hot) { NoiseScale = noise };
        var rng = new Random(seed + 81073);
        float nextHitch = 1 + rng.NextSingle() * 3;
        Resources.Searches = 0;
        Time.time = Time.realtimeSinceStartup = 0;
        var mod = new EspressoAssistantMod();
        mod.OnInitializeMelon();
        mod.OnSceneWasLoaded(0, "test");
        int finishedFrames = 0;
        for (Time.frameCount = 0; Time.time < 45; Time.frameCount++)
        {
            float dt = 1f / fps;
            if (mode != "flat") dt *= .70f + rng.NextSingle() * .60f;
            if (mode == "hitch" && Time.time >= nextHitch)
            {
                dt = .10f + .14f * rng.NextSingle();
                nextHitch += 2 + 3 * rng.NextSingle();
            }
            Time.deltaTime = Time.unscaledDeltaTime = dt;
            Keyboard.current.wasPressedThisFrame = Time.frameCount == 0;
            if (!machineFirst) mod.OnUpdate();
            Time.time += dt;
            Time.realtimeSinceStartup += dt;
            machine.Update();
            if (machineFirst) mod.OnUpdate();
            mod.OnLateUpdate();
            if (trace) Console.Error.WriteLine($"{Time.time:F4},{dt:F6},{machine.simTemperature:F6},{machine.simPressure:F6},{machine.temperatureDial.accumulatedValue:F5},{machine.pressureDial.accumulatedValue:F5},{machine.BrewElapsedSeconds:F6}");
            if (machine._loadedCup.IsInitialised && ++finishedFrames == 3) break;
        }
        var cup = machine._loadedCup;
        return new Row(fps, mode, hot, seed, cup.IsInitialised, cup.Quality, cup.TemperatureScore, cup.PressureScore,
            cup.TimingScore, machine.AbsT / machine.Samples, machine.AbsP / machine.Samples, machine.PeakT, machine.PeakP,
            machine.Preheat, 1000 * (machine.BrewElapsedSeconds - machine.idealBrewSeconds), Resources.Searches);
    }

    static void Summary(string name, IEnumerable<Row> all)
    {
        var rows = all.Where(r => r.OK).OrderBy(r => r.Score).ToArray();
        Console.Write($"{name,-9} {rows.Length,4}/{all.Count(),-4}");
        if (rows.Length == 0) { Console.WriteLine(); return; }
        Console.WriteLine($" {rows.Average(r=>r.Score),8:F4} {rows[(int)(rows.Length*.05)].Score,8:F4} {rows[0].Score,8:F4} {rows.Average(r=>r.Temp),8:F4} {rows.Average(r=>r.Press),8:F4} {rows.Average(r=>r.Timing),8:F4} {rows.Average(r=>r.MAET),9:F6} {rows.Average(r=>r.MAEP),9:F6} {rows.Max(r=>r.PeakT),7:F4} {rows.Max(r=>r.PeakP),7:F4} {rows.Average(r=>r.Warm),6:F3} {rows.Average(r=>r.Searches),7:F1}");
    }

    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        machineFirst = args.Contains("machine-first");
        if (args[0] == "edge") { Edge.RunAll(); return; }
        if (args[0] == "trace")
        {
            MelonLoader.Logger.Verbose = true;
            Console.WriteLine(Run(int.Parse(args[1]), args[2], args[3] == "hot", int.Parse(args[4]), 1, true));
            return;
        }
        var rows = new List<Row>();
        int seeds = args.Length > 1 ? int.Parse(args[1]) : 20;
        float noise = args.Length > 2 ? float.Parse(args[2]) : 1;
        foreach (int fps in new[] {15,20,30,37,45,60,90,144})
        foreach (string mode in new[] {"flat","jitter","hitch"})
        foreach (bool hot in new[] {false,true})
        for (int seed = 1; seed <= seeds; seed++) rows.Add(Run(fps, mode, hot, seed, noise, false));

        Console.WriteLine("Condition   OK/All    Quality      p05      min     Temp    Press   Timing     T-MAE     P-MAE   T-max   P-max   Warm   Scans");
        Summary("All", rows);
        foreach (var g in rows.GroupBy(r=>r.Hot)) Summary(g.Key ? "Hot" : "Cold", g);
        foreach (var g in rows.GroupBy(r=>r.Mode)) Summary(g.Key, g);
        foreach (var g in rows.GroupBy(r=>r.FPS)) Summary(g.Key + "fps", g);
        using var csv = File.CreateText(args[0]);
        var fields = typeof(Row).GetProperties();
        csv.WriteLine(string.Join(",", fields.Select(p => p.Name)));
        foreach (var r in rows) csv.WriteLine(string.Join(",", fields.Select(p => p.GetValue(r))));
    }
}
