using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(Rigidbody))]
public class HorrorEventTrigger : MonoBehaviour
{
    public UnityEvent onPlayerEnter = new UnityEvent();
    public bool once = true;
    bool fired;

    void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }
    void OnTriggerEnter(Collider other)
    {
        if (once && fired) return;
        if (!other.GetComponentInParent<PlayerMovement>()) return;
        fired = true;
        onPlayerEnter.Invoke();
    }
}
