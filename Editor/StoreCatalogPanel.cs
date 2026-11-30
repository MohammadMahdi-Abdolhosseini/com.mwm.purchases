using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.PackageManager.UI;
using UnityEngine;

namespace Mwm.Purchases
{
    public static class StoreCatalogPanel
    {
        private const string AssetPath = "Assets/Resources/MwmStoreCatalog.asset";

        private sealed class StoreSetupWindow : EditorWindow
        {
            [SerializeField] private int section;
            private Vector2 scroll;

            private void OnGUI()
            {
                section = GUILayout.Toolbar(section, new[] { "Setup", "Products" });
                using var view = new EditorGUILayout.ScrollViewScope(scroll);
                scroll = view.scrollPosition;
                if (section == 0)
                {
                    var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
                    foreach (string store in new[] { "bazaar", "myket" })
                        EditorGUILayout.LabelField(store, Array.Exists(packages,
                            item => item.name == "com.mwm.purchases." + store) ? "Installed" : "Adapter required");
                }
                Draw(section == 1);
            }
        }

        [MenuItem("Tools/MWM/Store Setup")]
        private static void OpenStoreSetup() => EditorWindow.GetWindow<StoreSetupWindow>("Store Setup");

        public static void Draw(bool products)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<StoreCatalog>(AssetPath);
            if (catalog == null)
            {
                if (GUILayout.Button("Create Store Catalog"))
                {
                    if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                        AssetDatabase.CreateFolder("Assets", "Resources");
                    catalog = ScriptableObject.CreateInstance<StoreCatalog>();
                    AssetDatabase.CreateAsset(catalog, AssetPath);
                    AssetDatabase.SaveAssets();
                }
                return;
            }

            if (!products)
            {
                var serialized = new SerializedObject(catalog);
                EditorGUILayout.PropertyField(serialized.FindProperty("bazaarPublicKey"), new GUIContent("Bazaar public key"));
                EditorGUILayout.PropertyField(serialized.FindProperty("myketPublicKey"), new GUIContent("Myket public key"));
                if (serialized.ApplyModifiedProperties())
                    AssetDatabase.SaveAssets();
                return;
            }

            for (int index = 0; index < catalog.products.Length; index++)
            {
                int row = index;
                var entry = catalog.products[index];
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(entry.productId, $"{entry.bazaarSku} / {entry.myketSku}");
                    if (GUILayout.Button("Edit", GUILayout.Width(55)))
                        SkuPopup.Open(catalog, row);
                    if (GUILayout.Button("Delete", GUILayout.Width(65)))
                    {
                        Save(catalog, catalog.products.Where((_, i) => i != row).ToArray());
                        break;
                    }
                }
            }
            if (GUILayout.Button("Add SKU"))
                SkuPopup.Open(catalog, -1);
            if (GUILayout.Button("Open Store Debug Shop"))
            {
                string scene = AssetDatabase.IsValidFolder("Assets/Samples")
                    ? AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Samples" })
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .FirstOrDefault(path => path.EndsWith("/Store Debug Shop.unity", StringComparison.Ordinal))
                    : null;
                if (scene == null)
                {
                    var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StoreCatalogPanel).Assembly);
                    if (package == null)
                        return;
                    var sample = Sample.FindByPackage(package.name, package.version)
                        .FirstOrDefault(item => item.displayName == "Store Debug Shop");
                    if (string.IsNullOrEmpty(sample.displayName))
                    {
                        EditorUtility.DisplayDialog("Store Debug Shop", "The sample is missing from this package.", "OK");
                        return;
                    }
                    if (!EditorUtility.DisplayDialog("Store Debug Shop", "Import the Store Debug Shop sample?",
                            "Import", "Cancel") || !sample.Import())
                        return;
                    scene = sample.importPath.Replace('\\', '/') + "/Store Debug Shop.unity";
                    if (System.IO.Path.IsPathRooted(scene))
                        scene = System.IO.Path.GetRelativePath(System.IO.Directory.GetCurrentDirectory(), scene).Replace('\\', '/');
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                    {
                        EditorUtility.DisplayDialog("Store Debug Shop", "The sample was imported, but its scene could not be found.", "OK");
                        return;
                    }
                }
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(scene);
            }
        }

        private static void Save(StoreCatalog catalog, StoreCatalog.Entry[] products)
        {
            Undo.RecordObject(catalog, "Edit store catalog");
            catalog.products = products;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        private sealed class SkuPopup : EditorWindow
        {
            private StoreCatalog catalog;
            private int index;
            private StoreCatalog.Entry entry;
            private StoreCatalog.Entry originalEntry;
            private string error;

            internal static void Open(StoreCatalog catalog, int index)
            {
                var popup = CreateInstance<SkuPopup>();
                popup.titleContent = new GUIContent(index < 0 ? "Add SKU" : "Edit SKU");
                popup.catalog = catalog;
                popup.index = index;
                var original = index < 0 ? new StoreCatalog.Entry() : catalog.products[index];
                popup.originalEntry = original;
                popup.entry = new StoreCatalog.Entry
                {
                    productId = original.productId, kind = original.kind,
                    bazaarSku = original.bazaarSku, myketSku = original.myketSku
                };
                popup.ShowUtility();
            }

            private void OnGUI()
            {
                if (!catalog || entry == null) { Close(); return; }
                entry.productId = EditorGUILayout.TextField("Product ID", entry.productId ?? "");
                entry.kind = (ProductKind)EditorGUILayout.EnumPopup("Kind", entry.kind);
                entry.bazaarSku = EditorGUILayout.TextField("Bazaar SKU", entry.bazaarSku ?? "");
                entry.myketSku = EditorGUILayout.TextField("Myket SKU", entry.myketSku ?? "");
                if (!string.IsNullOrEmpty(error))
                    EditorGUILayout.HelpBox(error, MessageType.Error);
                if (!GUILayout.Button("Save"))
                    return;

                entry.productId = entry.productId.Trim();
                entry.bazaarSku = entry.bazaarSku.Trim();
                entry.myketSku = entry.myketSku.Trim();
                var updated = catalog.products.ToList();
                if (index < 0) updated.Add(entry);
                else if (index < updated.Count && ReferenceEquals(updated[index], originalEntry)) updated[index] = entry;
                else { error = "The product list changed. Reopen this editor."; return; }
                error = StoreCatalog.ValidationError(updated);
                if (error != null)
                    return;
                Save(catalog, updated.ToArray());
                Close();
            }
        }
    }
}
