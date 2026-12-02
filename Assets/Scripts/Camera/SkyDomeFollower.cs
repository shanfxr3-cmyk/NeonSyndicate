using UnityEngine;

public class SkyDomeFollower : MonoBehaviour
{
    public Transform Target;

    private void LateUpdate()
    {
        if (Target != null)
        {
            transform.position = Target.position;
            transform.rotation = Quaternion.identity;
        }
    }
}
