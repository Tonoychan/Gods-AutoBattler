using UnityEngine;
using UnityEngine.UI;

/// <summary>On a coin or gem "+" button (added by the UI builders): opens the Store on that tab, from any screen or scene.</summary>
[RequireComponent(typeof(Button))]
public class StoreLink : MonoBehaviour
{
    public bool coins;

    void Awake() => GetComponent<Button>().onClick.AddListener(() => StoreScreen.OpenShared(transform, coins));
}
