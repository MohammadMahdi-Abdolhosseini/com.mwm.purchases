using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mwm.Purchases
{
    [CustomEditor(typeof(EntitlementListener))]
    [CanEditMultipleObjects]
    internal sealed class EntitlementListenerEditor : Editor
    {
        private static readonly Color HeadingColor = new(0.35f, 0.72f, 0.84f);

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawHeading("Ownership");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("source"));
            DrawEntitlementPicker(serializedObject.FindProperty("entitlementId"));
            EditorGUILayout.Space();
            DrawHeading("Unity Events");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onUnknown"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onNotOwned"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onOwned"));
            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawEntitlementPicker(SerializedProperty property)
        {
            var catalog = StoreCatalog.Load();
            var ids = catalog ? catalog.EntitlementIds() : Array.Empty<string>();
            string current = property.stringValue;
            bool mixed = property.hasMultipleDifferentValues;
            int currentIndex = Array.IndexOf(ids.ToArray(), current);
            bool missing = !mixed && !string.IsNullOrEmpty(current) && currentIndex < 0;
            string placeholder = missing ? $"Missing: {current}" : "Select an entitlement…";
            string[] labels = new[] { placeholder }.Concat(ids).ToArray();

            bool previousMixedValue = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = mixed;
            using (new EditorGUI.DisabledScope(ids.Count == 0))
            {
                var label = new GUIContent("Entitlement");
                Rect rect = EditorGUILayout.GetControlRect();
                EditorGUI.BeginProperty(rect, label, property);
                int picked = EditorGUI.Popup(rect, label, mixed ? 0 : currentIndex + 1,
                    labels.Select(value => new GUIContent(value)).ToArray());
                if (picked > 0 && (mixed || picked != currentIndex + 1))
                    property.stringValue = ids[picked - 1];
                EditorGUI.EndProperty();
            }
            EditorGUI.showMixedValue = previousMixedValue;

            if (missing)
                EditorGUILayout.HelpBox($"'{current}' is missing from Store Setup > Products. Select a replacement.",
                    MessageType.Warning);
            if (ids.Count == 0)
                EditorGUILayout.HelpBox("Add entitlement IDs in Store Setup > Products to populate this dropdown.",
                    MessageType.Info);
        }

        internal static void DrawHeading(string title)
        {
            Color previous = GUI.color;
            GUI.color = HeadingColor;
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            GUI.color = previous;
        }
    }

    [CustomEditor(typeof(EntitlementSource))]
    internal sealed class EntitlementSourceEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EntitlementListenerEditor.DrawHeading("Purchase Ownership");
            var source = (EntitlementSource)target;
            EditorGUILayout.HelpBox(source.Ownership == null
                ? "Bind the purchase service from your billing initializer."
                : "This source is bound to the purchase service.", MessageType.Info);
        }
    }
}
