using System;

namespace MelonLoader
{
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class MelonInfoAttribute : Attribute
    {
        public MelonInfoAttribute(Type type, string name, string version, string author) {}
    }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class MelonGameAttribute : Attribute
    {
        public MelonGameAttribute(string developer, string game) {}
    }
    public class MelonMod
    {
        public Logger LoggerInstance { get; } = new();
        public virtual void OnInitializeMelon() {}
        public virtual void OnDeinitializeMelon() {}
        public virtual void OnSceneWasLoaded(int index, string scene) {}
        public virtual void OnSceneWasUnloaded(int index, string scene) {}
        public virtual void OnUpdate() {}
        public virtual void OnLateUpdate() {}
        public virtual void OnGUI() {}
    }
    public sealed class Logger
    {
        public static bool Verbose;
        public string LastWarning;
        public void Msg(string s) { if (Verbose) Console.Error.WriteLine(s); }
        public void Warning(string s) { LastWarning = s; Msg(s); }
        public void Error(string s) { throw new Exception(s); }
    }
}

namespace UnityEngine
{
    public enum EventType { Repaint, Layout }
    public class Event { public static Event current = new(); public EventType type = EventType.Repaint; }
    public static class Application { public static bool isFocused = true; }
    public static class Time
    {
        public static float deltaTime, unscaledDeltaTime, realtimeSinceStartup, time, timeScale = 1;
        public static int frameCount;
    }
    public class Scene { public bool IsValid() => true; public bool isLoaded = true; }
    public class GameObject { public Scene scene = new(); public bool activeInHierarchy = true; }
    public static class Resources
    {
        public static Il2Cpp.EspressoBrewingController machine;
        public static int Searches;
        public static T[] FindObjectsOfTypeAll<T>() {
            Searches++;
            return machine is T t ? new T[] {t} : Array.Empty<T>();
        }
    }
    public static class Screen { public static int width = 1920, height = 1080; }
    public struct Rect
    {
        public float x,y,width,height;
        public Rect(float x, float y, float w, float h) { this.x=x; this.y=y; width=w; height=h; }
    }
    public struct Color { public Color(float r, float g, float b, float a = 1) {} }
    public static class GUI
    {
        public static Color color;
        public static void Box(Rect rect, string text) {}
        public static void Label(Rect rect, string text) {}
    }
}

namespace UnityEngine.InputSystem
{
    public enum Key { F10 }
    public class Keyboard
    {
        public static Keyboard current = new();
        public Keyboard this[Key k] => this;
        public bool wasPressedThisFrame;
    }
}

namespace Il2Cpp
{
    public class ItemSlot { public bool HasItem = true; }
    public class CoffeeGroundsCan { public float baseQuality = 1f; public string coffeeLabel = "Coffee Noté"; }
    public class Interactable { }
    public class LookAtTarget
    {
        public bool isActive = true, _isHovered;
        public Interactable interactable = new();
        public Action Click;
        public int Clicks;
        public void UpdateHover(bool a, bool b) { _isHovered = a; }
        public void HandleClickDownFromManager(Interactable target) { if (!isActive) return; Clicks++; Click?.Invoke(); }
        public void HandleClickUpFromManager(Interactable target) {}
    }
    public class DialInteractable
    {
        public float minOutputValue, maxOutputValue, minRotationAngle, maxRotationAngle = 270f;
        public float accumulatedValue, currentRotationAngle, clampCenterValue;
        public DialInteractable(float max) { maxOutputValue = accumulatedValue = max; clampCenterValue = max / 2; }
    }
    public class EspressoCup
    {
        public bool IsInitialised;
        public bool IsEmpty => !IsInitialised;
        public float Quality, TemperatureScore, PressureScore, TimingScore;
    }
}
