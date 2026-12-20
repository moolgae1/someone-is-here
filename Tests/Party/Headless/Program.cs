using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using UnityEngine;
using HouseParty;
using static HouseParty.Guest;

static class Sim
{
    static PartySimulationManager m;
    static int pass, fail;
    static int T(int hhmm) => hhmm / 100 * 60 + hhmm % 100;
    static void At(int hhmm)
    {
        int target = T(hhmm);
        if (m.State.Now > target) throw new Exception($"backward {hhmm} (now {m.State.Clock})");
        m.AdvanceMinutes(target - m.State.Now);
    }
    static void Assert(bool ok, string what)
    {
        if (!ok) throw new Exception($"{m.State.Clock} {what}  [" + string.Join(",", Enum.GetValues<Guest>().Select(g => m[g].ActionId)) + "]");
    }
    static string Status()
    {
        var s = m.State;
        return $"취기{s.Drunkenness} 열기{s.Heat} 추위{s.Cold}({s.ColdPoints}) 창문{(s.WindowOpen ? "열림" : "닫힘")} 선풍기{(s.Active(Signal.ColdWind) ? "켬" : "끔")} 후드{s.Hoodie} 얼룩{(s.Stained ? "O" : "X")} 헤드폰{s.Headphones}";
    }
    static void Test(string name, Action body, bool show = false)
    {
        m.Restart();
        try
        {
            body();
            pass++;
            Console.WriteLine($"PASS {name}  @{m.State.Clock}  {m.State.Ending}  {Status()}");
        }
        catch (Exception e)
        {
            fail++; show = true;
            Console.WriteLine($"FAIL {name}  {e.Message}");
        }
        if (show || Environment.GetEnvironmentVariable("JOURNAL") == name)
            foreach (var line in m.Journal) Console.WriteLine("    " + line);
    }
    static int Find(string text) // minute when a journal line containing text first appears
    {
        var line = m.Journal.FirstOrDefault(l => l.Contains(text));
        return line == null ? -1 : int.Parse(line.Substring(0, 2)) * 100 + int.Parse(line.Substring(3, 2));
    }

    static void Main(string[] args)
    {
        string project = args[0];
        Resources.Root = Path.Combine(project, "Assets/Resources");
        var scene = JsonDocument.Parse(File.ReadAllText(args[1])).RootElement;
        var map = new PartyMap();
        foreach (var f in typeof(PartyMap).GetFields().Where(f => f.FieldType == typeof(Transform)))
        {
            var t = new Transform(f.Name);
            if (scene.GetProperty("map").TryGetProperty(f.Name, out var p))
                t.position = new Vector3(p[0].GetSingle(), p[1].GetSingle(), 0);
            f.SetValue(map, t);
        }
        var actors = new PartyNpc[5];
        for (int i = 0; i < 5; i++)
        {
            var t = new Transform(((Guest)i).ToString());
            var p = scene.GetProperty("guests")[i];
            t.position = new Vector3(p[0].GetSingle(), p[1].GetSingle(), 0);
            actors[i] = new PartyNpc { identity = (Guest)i, transform = t };
        }
        m = new PartySimulationManager { transform = new Transform("Manager") };
        m.Boot(actors, map);
        Scenarios.Run(Test, At, Assert, Find, m);
        Console.WriteLine($"\n{pass} passed, {fail} failed");
        Environment.Exit(fail == 0 ? 0 : 1);
    }
}
