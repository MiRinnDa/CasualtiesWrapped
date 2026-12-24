// Compile ONLY in the headless harness; not game code or runtime dependencies.
using System;
using System.IO;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        public bool DestroyedForFixture;
        public static implicit operator bool (Object o)
        {
            return !ReferenceEquals(o, null)&&!o.DestroyedForFixture;
        }

        public int GetInstanceID()
        {
            return GetHashCode();
        }
    }

    public class MonoBehaviour : Object
    {
    }

    public enum KeyCode
    {
        F7,
        F8,
        PageUp,
        PageDown
    }

    public static class Input
    {
        public static KeyCode? Press;
        public static bool GetKeyDown(KeyCode k)
        {
            return k == Press;
        }
    }

    public static class Time
    {
        public static float unscaledTime;
    }
}

namespace BepInEx
{
    public class BepInPlugin : Attribute
    {
        public BepInPlugin(string a, string b, string c)
        {
        }
    }

    public class BepInDependency : Attribute
    {
        public enum DependencyFlags
        {
            HardDependency
        }

        public BepInDependency(string a, DependencyFlags b)
        {
        }
    }

    public class BaseUnityPlugin : UnityEngine.MonoBehaviour
    {
        protected Sink Logger = new Sink();
    }

    public class Sink
    {
        public void LogInfo(object s)
        {
            Console.WriteLine(s);
        }

        public void LogWarning(object s)
        {
            Console.WriteLine(s);
        }
    }

    public static class Paths
    {
        public static string ConfigPath, ManagedPath;
    }
}

namespace HarmonyLib
{
    public static class Priority
    {
        public const int First = 800, Last = 0;
    }

    public class HarmonyMethod
    {
        public int priority;
        public HarmonyMethod(MethodInfo m)
        {
        }
    }

    public class Harmony
    {
        public Harmony(string id)
        {
        }

        public void Patch(MethodInfo t, HarmonyMethod a, HarmonyMethod b,HarmonyMethod transpiler=null,HarmonyMethod finalizer=null,HarmonyMethod manipulator=null)
        {
        }

        public void UnpatchSelf()
        {
        }
    }
}
