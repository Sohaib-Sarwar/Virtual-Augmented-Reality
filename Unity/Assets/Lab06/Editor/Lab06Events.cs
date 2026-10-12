using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace Lab06.EditorTools
{
    /// <summary>
    /// Writes <b>persistent</b> UnityEvent listeners — the ones that show up as rows in
    /// the Inspector's On Click () / On Value Changed () lists.
    ///
    /// This matters more than it looks. Calling <c>button.onClick.AddListener(...)</c>
    /// from a build script registers a *runtime* listener: it works, but the Inspector
    /// list stays empty, and Lab 06's deliverable 2 explicitly requires screenshots of
    /// "the On Click / On Value Changed events of your UI elements". A runtime listener
    /// would also evaporate the moment the scene reloads.
    ///
    /// Unity has no public API for authoring persistent calls with arbitrary modes
    /// (UnityEventTools covers only some shapes, and not property setters at all), so
    /// these are written straight into the serialised form:
    ///
    ///   m_PersistentCalls.m_Calls[i]
    ///     ├── m_Target                     the object the call is made on
    ///     ├── m_TargetAssemblyTypeName     "Namespace.Type, AssemblyName"
    ///     ├── m_MethodName                 "SetActive", "set_moveSpeed", …
    ///     ├── m_Mode                       PersistentListenerMode
    ///     ├── m_Arguments                  the stored argument, for static modes
    ///     └── m_CallState                  RuntimeOnly / EditorAndRuntime / Off
    ///
    /// Properties are bound through their compiler-generated setter, which is what the
    /// Inspector itself picks when you choose a property from the dropdown: a property
    /// called <c>moveSpeed</c> is invoked as <c>set_moveSpeed</c>.
    /// </summary>
    public static class Lab06Events
    {
        /// <summary>
        /// How the argument is supplied. <see cref="PersistentListenerMode.EventDefined"/>
        /// is the "Dynamic" group in the Inspector — the event passes its own value
        /// (the slider's float, the dropdown's int). Every other mode is the "Static"
        /// group, where a fixed value typed into the Inspector is passed instead.
        /// </summary>
        public const PersistentListenerMode Dynamic = PersistentListenerMode.EventDefined;

        // ------------------------------------------------------------- public API

        /// <summary>Dynamic call: the event passes its own value to the method.</summary>
        public static void BindDynamic(Object owner, string eventPath, Object target, string method)
            => Write(owner, eventPath, target, method, Dynamic, null);

        /// <summary>Static call with no argument, e.g. <c>MessageCycler.NextMessage()</c>.</summary>
        public static void BindVoid(Object owner, string eventPath, Object target, string method)
            => Write(owner, eventPath, target, method, PersistentListenerMode.Void, null);

        /// <summary>Static bool, e.g. <c>GameObject.SetActive(false)</c>.</summary>
        public static void BindBool(Object owner, string eventPath, Object target, string method, bool value)
            => Write(owner, eventPath, target, method, PersistentListenerMode.Bool, value);

        /// <summary>Static string, e.g. <c>SceneLoader.LoadScene("Lab6_SecondScene")</c>.</summary>
        public static void BindString(Object owner, string eventPath, Object target, string method, string value)
            => Write(owner, eventPath, target, method, PersistentListenerMode.String, value);

        /// <summary>Static float.</summary>
        public static void BindFloat(Object owner, string eventPath, Object target, string method, float value)
            => Write(owner, eventPath, target, method, PersistentListenerMode.Float, value);

        /// <summary>Static int.</summary>
        public static void BindInt(Object owner, string eventPath, Object target, string method, int value)
            => Write(owner, eventPath, target, method, PersistentListenerMode.Int, value);

        /// <summary>
        /// Removes every persistent call from an event. Called before binding so the
        /// scene builder stays idempotent instead of stacking duplicate rows each run.
        /// </summary>
        public static void Clear(Object owner, string eventPath)
        {
            var so = new SerializedObject(owner);
            SerializedProperty calls = FindCalls(so, eventPath, owner);
            if (calls == null)
                return;

            calls.ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // --------------------------------------------------------------- internals

        private static void Write(Object owner, string eventPath, Object target,
                                  string method, PersistentListenerMode mode, object argument)
        {
            if (owner == null || target == null)
            {
                Debug.LogWarning($"[Lab 06] Cannot bind '{eventPath}' → {method}: owner or target is null.");
                return;
            }

            var so = new SerializedObject(owner);
            SerializedProperty calls = FindCalls(so, eventPath, owner);
            if (calls == null)
                return;

            int index = calls.arraySize;
            calls.InsertArrayElementAtIndex(index);
            SerializedProperty call = calls.GetArrayElementAtIndex(index);

            call.FindPropertyRelative("m_Target").objectReferenceValue = target;
            call.FindPropertyRelative("m_MethodName").stringValue = method;
            call.FindPropertyRelative("m_Mode").enumValueIndex = (int)mode;
            // RuntimeOnly matches what the Inspector defaults to, and keeps the editor
            // from firing scene-changing callbacks while you are just clicking around.
            call.FindPropertyRelative("m_CallState").enumValueIndex = (int)UnityEventCallState.RuntimeOnly;

            SerializedProperty typeName = call.FindPropertyRelative("m_TargetAssemblyTypeName");
            if (typeName != null)
                typeName.stringValue = AssemblyTypeName(target.GetType());

            SerializedProperty args = call.FindPropertyRelative("m_Arguments");
            ResetArguments(args);

            switch (mode)
            {
                case PersistentListenerMode.Bool:
                    args.FindPropertyRelative("m_BoolArgument").boolValue = (bool)argument;
                    break;
                case PersistentListenerMode.String:
                    args.FindPropertyRelative("m_StringArgument").stringValue = (string)argument;
                    break;
                case PersistentListenerMode.Float:
                    args.FindPropertyRelative("m_FloatArgument").floatValue = (float)argument;
                    break;
                case PersistentListenerMode.Int:
                    args.FindPropertyRelative("m_IntArgument").intValue = (int)argument;
                    break;
                case PersistentListenerMode.Object:
                    args.FindPropertyRelative("m_ObjectArgument").objectReferenceValue = (Object)argument;
                    args.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName").stringValue =
                        argument != null ? AssemblyTypeName(argument.GetType()) : string.Empty;
                    break;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(owner);
        }

        private static SerializedProperty FindCalls(SerializedObject so, string eventPath, Object owner)
        {
            SerializedProperty unityEvent = so.FindProperty(eventPath);
            if (unityEvent == null)
            {
                // An error, not a warning: a dropped binding means an empty event row
                // in the Inspector, which is exactly what the deliverable asks for a
                // screenshot of. It must never pass quietly.
                Debug.LogError(
                    $"[Lab 06] No serialized event '{eventPath}' on {owner.GetType().Name}. " +
                    "Backing field names differ: Button uses m_OnClick, Slider and TMP_Dropdown use " +
                    "m_OnValueChanged, but Toggle uses a public field called onValueChanged.", owner);
                return null;
            }

            SerializedProperty calls = unityEvent.FindPropertyRelative("m_PersistentCalls.m_Calls");
            if (calls == null)
                Debug.LogWarning($"[Lab 06] '{eventPath}' on {owner.GetType().Name} is not a UnityEvent.");

            return calls;
        }

        private static void ResetArguments(SerializedProperty args)
        {
            args.FindPropertyRelative("m_ObjectArgument").objectReferenceValue = null;
            args.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName").stringValue = string.Empty;
            args.FindPropertyRelative("m_IntArgument").intValue = 0;
            args.FindPropertyRelative("m_FloatArgument").floatValue = 0f;
            args.FindPropertyRelative("m_StringArgument").stringValue = string.Empty;
            args.FindPropertyRelative("m_BoolArgument").boolValue = false;
        }

        /// <summary>
        /// "Namespace.Type, AssemblyName" — the shortened assembly-qualified form Unity
        /// stores, without the version/culture/token that the full name carries.
        /// </summary>
        private static string AssemblyTypeName(Type type)
            => $"{type.FullName}, {type.Assembly.GetName().Name}";

        // ------------------------------------------------- serialized event paths

        /// <summary>Backing-field names of the events this lab wires.</summary>
        public static class Path
        {
            // These are NOT consistent across Unity UI, which is a real trap: Button
            // and Slider keep their events in private m_-prefixed serialized fields,
            // but Toggle exposes its own as a plain public field called
            // onValueChanged. Using "m_OnValueChanged" for a Toggle silently finds
            // nothing, and the binding is dropped without an error.
            public const string ButtonClick = "m_OnClick";
            public const string SliderValueChanged = "m_OnValueChanged";
            public const string ToggleValueChanged = "onValueChanged";
            public const string DropdownValueChanged = "m_OnValueChanged";

            /// <summary>Plain public UnityEvent fields serialise under their own name.</summary>
            public const string MessageCyclerComplete = "onComplete";
        }

        /// <summary>
        /// Property setters, spelled the way UnityEvent stores them. A property named
        /// <c>moveSpeed</c> is invoked through its generated <c>set_moveSpeed</c> method.
        /// </summary>
        public static string Setter(string propertyName) => "set_" + propertyName;
    }
}
