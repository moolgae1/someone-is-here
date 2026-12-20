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
        // Furniture footprints from the layout tables, 108 px per unit, so routes are checked against real obstacles.
        foreach (var (file, shift) in new[] { ("LivingRoomLayout", 0f), ("UpstairsLayout", 25f) })
        {
            var rows = JsonDocument.Parse(File.ReadAllText(Path.Combine(Resources.Root, "Party", file + ".json")))
                .RootElement.GetProperty("Rows");
            foreach (var row in rows.EnumerateArray())
            {
                string anchor = row.GetProperty("Anchor").GetString();
                float width = row.GetProperty("Width").GetSingle(), height = row.GetProperty("Height").GetSingle();
                var field = string.IsNullOrEmpty(anchor) ? null : typeof(PartyMap).GetField(anchor);
                if (field == null || width <= 0 || field.GetValue(map) is not Transform t || t.art != null) continue;
                float left = (row.GetProperty("Left").GetSingle() - 960) / 108 + shift;
                float top = (540 - row.GetProperty("Top").GetSingle()) / 108;
                t.art = new SpriteRenderer
                {
                    sprite = new Sprite(),
                    bounds = new Bounds { min = new Vector3(left, top - height / 108, 0), max = new Vector3(left + width / 108, top, 0) }
                };
            }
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
        // PartyRoomProps adds the TV in front of the sofa: 81 x 40 px art at 27.57 px per unit.
        if (Environment.GetEnvironmentVariable("NO_TV") == null)
        {
            var sofa = map.Sofa.position;
            var tv = new Transform("TV") { position = new Vector3(sofa.x, sofa.y - 3.26f, 0) };
            float hw = 81 / 27.57f / 2, hh = 40 / 27.57f / 2;
            tv.art = new SpriteRenderer
            {
                sprite = new Sprite(),
                bounds = new Bounds { min = new Vector3(tv.position.x - hw, tv.position.y - hh, 0), max = new Vector3(tv.position.x + hw, tv.position.y + hh, 0) }
            };
            map.Tv = tv;
            map.AddFurniture(tv);
        }
        if (Environment.GetEnvironmentVariable("SEARCH") != null) { Console.SetOut(TextWriter.Null); var o = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true }; Scenarios.SearchOut = o; Scenarios.Search(m); return; }
        Scenarios.Run(Test, At, Assert, Find, m);
        Console.WriteLine($"\n{pass} passed, {fail} failed");
        Environment.Exit(fail == 0 ? 0 : 1);
    }
}
