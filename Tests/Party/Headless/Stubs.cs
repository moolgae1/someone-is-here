// Minimal UnityEngine stand-ins so the party logic compiles and runs under plain .NET.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new(0, 0);
        public static Vector2 right => new(1, 0);
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => MathF.Sqrt(sqrMagnitude);
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float f) => new(a.x * f, a.y * f);
        public static Vector2 operator *(float f, Vector2 a) => new(a.x * f, a.y * f);
        public static bool operator ==(Vector2 a, Vector2 b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override bool Equals(object o) => o is Vector2 v && v == this;
        public override int GetHashCode() => HashCode.Combine(x, y);
        public static implicit operator Vector3(Vector2 v) => new(v.x, v.y, 0);
        public static implicit operator Vector2(Vector3 v) => new(v.x, v.y);
        public override string ToString() => $"({x:0.00}, {y:0.00})";
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 right => new(1, 0, 0);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float f) => new(a.x * f, a.y * f, a.z * f);
    }
    public struct Quaternion { }
    public struct Rect
    {
        public float xMin, yMin, xMax, yMax;
        public static Rect MinMaxRect(float a, float b, float c, float d) => new() { xMin = a, yMin = b, xMax = c, yMax = d };
        public bool Contains(Vector2 p) => p.x >= xMin && p.x < xMax && p.y >= yMin && p.y < yMax;
    }
    public struct Bounds { public Vector3 min, max; }
    public static class Mathf
    {
        public const float PI = MathF.PI;
        public static float Abs(float v) => MathF.Abs(v);
        public static int Abs(int v) => Math.Abs(v);
        public static float Max(float a, float b) => MathF.Max(a, b);
        public static float Min(float a, float b) => MathF.Min(a, b);
        public static float Sin(float v) => MathF.Sin(v);
        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
    }
    public class Object
    {
        public string name = "";
        public static implicit operator bool(Object o) => o != null;
        public static T FindAnyObjectByType<T>() where T : class => null;
    }
    public class Component : Object
    {
        public Transform transform;
        public GameObject gameObject => transform.gameObject;
        public T GetComponent<T>() where T : class => null;
        public bool TryGetComponent<T>(out T c) where T : class
        {
            c = (this as Transform ?? transform)?.art as T;
            return c != null;
        }
    }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }
    public class Transform : Component
    {
        public SpriteRenderer art; // headless furniture footprint
        public Vector3 position;
        public Quaternion localRotation;
        GameObject go;
        public new GameObject gameObject => go;
        public Transform(string n = "") { name = n; transform = this; go = new GameObject(this); }
    }
    public class GameObject : Object
    {
        public Transform transform;
        public bool activeInHierarchy = true;
        public GameObject(Transform t) { transform = t; }
        public void SetActive(bool on) => activeInHierarchy = on;
        public T AddComponent<T>() where T : Component, new() => new T { transform = transform };
    }
    public class Sprite : Object { }
    public class SpriteRenderer : Component { public Sprite sprite; public Bounds bounds; }
    public class TextAsset : Object { public string text; }
    public static class Resources
    {
        public static string Root = ".";
        public static T Load<T>(string path) where T : class =>
            new TextAsset { text = File.ReadAllText(Path.Combine(Root, path + ".json")) } as T;
    }
    public static class JsonUtility
    {
        public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { IncludeFields = true });
    }
    public static class Time { public static float time, deltaTime; public static int frameCount; }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); public static void LogError(object o, object c = null) => Console.WriteLine(o);
        public static int Warnings; public static void LogWarning(object o) { Warnings++; Console.WriteLine("WARN " + o); } }
    public class SerializeField : Attribute { }
    public class DisallowMultipleComponent : Attribute { }
    public class Min : Attribute { public Min(float v) { } }
    public class Range : Attribute { public Range(float a, float b) { } }
    public class Tooltip : Attribute { public Tooltip(string s) { } }
    public class Header : Attribute { public Header(string s) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethod : Attribute { public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t) { } }
}
namespace HouseParty
{
    using UnityEngine;
    public class PartySprite : MonoBehaviour { }
    // Stand-ins for the members defined in PartyControls.cs, PartyHud.cs and PartyRoomProps.cs.
    public sealed partial class PartySimulationManager
    {
        sealed class Mute { public void PlayOneShot(object clip) { } }
        readonly Mute sound = new();
        readonly object rattle = null;
        float shakeTime;
        int popup;
        public bool InCinematic => false;
        bool EndingClockRuns => false;
        public bool ClockRunning => true;
        void BeginIntro() { }
        void UpdateCinematic() { }
        void UpdateMusic() { }
        void SpeedKeys() { }
        void UpdateSound() { }
        bool shakeAgain;
        bool Sfx(string name, int floor = 0, float volume = 1f) => false;
        public readonly List<string> Notices = new();
        void InitializeControls() { }
        void ResetControls() { }
        void HandleControls() { }
        void UpdateProps() { }
        void Notice(string text) => Notices.Add(text);
        public void Boot(PartyNpc[] actors, PartyMap world) { guests = actors; map = world; OnEnable(); }
    }
}
