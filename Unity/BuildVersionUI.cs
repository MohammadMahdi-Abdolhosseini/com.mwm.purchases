using TMPro;
using UnityEngine;

namespace Mwm.Purchases
{
    [RequireComponent(typeof(TextMeshProUGUI))]
    [AddComponentMenu("MWM/Build Version UI")]
    public sealed class BuildVersionUI : MonoBehaviour
    {
        private void OnEnable() => GetComponent<TextMeshProUGUI>().text = "v" + Application.version;
    }
}
