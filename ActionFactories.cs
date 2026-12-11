using System;
using System.Reflection;
using Il2CppInterop.Runtime;
using UnityEngine.Events;

namespace NpcSocial
{
    public static class UnityActionFactory
    {
        private static MethodInfo implicitMethod;

        public static UnityAction From(Action action)
        {
            if (action == null) return null;

            if (implicitMethod == null)
            {
                implicitMethod = typeof(UnityAction).GetMethod(
                    "op_Implicit",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null,
                    new Type[] { typeof(Action) },
                    null);
            }

            if (implicitMethod != null)
            {
                return (UnityAction)implicitMethod.Invoke(null, new object[] { action });
            }

            return (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), action.Target, action.Method);
        }
    }

    public static class Il2CppActionFactory
    {
        private static MethodInfo implicitMethod;

        public static Il2CppSystem.Action From(Action action)
        {
            if (action == null) return null;

            try
            {
                return DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(action);
            }
            catch
            {
            }

            if (implicitMethod == null)
            {
                implicitMethod = typeof(Il2CppSystem.Action).GetMethod(
                    "op_Implicit",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null,
                    new Type[] { typeof(Action) },
                    null);
            }

            if (implicitMethod != null)
            {
                return (Il2CppSystem.Action)implicitMethod.Invoke(null, new object[] { action });
            }

            return null;
        }
    }
}
