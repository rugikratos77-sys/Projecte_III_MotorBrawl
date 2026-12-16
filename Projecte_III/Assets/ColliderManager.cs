using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ColliderManager : MonoBehaviour
{
    public List<string> tagsToListen = new List<string>();
    public bool triggered = false;
    private readonly HashSet<Collider> _overlapping = new HashSet<Collider>();

    private bool MatchesAnyTag(Collider other)
    {
        if (other == null || tagsToListen == null) return false;
        for (int i = 0; i < tagsToListen.Count; i++)
        {
            string t = tagsToListen[i];
            if (!string.IsNullOrEmpty(t) && other.CompareTag(t))
                return true;
        }
        return false;
    }

    private void OnDisable()
    {
        _overlapping.Clear();
        triggered = false;
    }

    private void OnTriggerStay(Collider other)
    {
        if (MatchesAnyTag(other))
        {
            _overlapping.Add(other);
            triggered = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other != null && _overlapping.Remove(other))
        {
            _overlapping.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
            triggered = _overlapping.Count > 0;
        }
    }
}
