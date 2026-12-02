using UnityEngine;

public class ProceduralPedestrianPoseGuard : MonoBehaviour
{
    private Transform _leftArm, _leftForeArm, _leftHand;
    private Transform _rightArm, _rightForeArm, _rightHand;
    private Transform _leftUpLeg, _leftLeg, _leftFoot;
    private Transform _rightUpLeg, _rightLeg, _rightFoot;
    private bool _forceProcedural;
    private float _phase;

    public void BindSkeleton(Transform root, bool forceProcedural)
    {
        _forceProcedural = forceProcedural;
        _phase = Random.Range(0f, Mathf.PI * 2f);
        if (root == null) return;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("leftarm") && !n.Contains("fore")) _leftArm = t;
            else if (n.Contains("rightarm") && !n.Contains("fore")) _rightArm = t;
            else if (n.Contains("leftforearm")) _leftForeArm = t;
            else if (n.Contains("rightforearm")) _rightForeArm = t;
            else if (n.Contains("lefthand") && !n.Contains("thumb") && !n.Contains("index") && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky")) _leftHand = t;
            else if (n.Contains("righthand") && !n.Contains("thumb") && !n.Contains("index") && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky")) _rightHand = t;
            else if (n.Contains("leftupleg")) _leftUpLeg = t;
            else if (n.Contains("rightupleg")) _rightUpLeg = t;
            else if (n.Contains("leftleg") && !n.Contains("up")) _leftLeg = t;
            else if (n.Contains("rightleg") && !n.Contains("up")) _rightLeg = t;
            else if (n.Contains("leftfoot") && !n.Contains("toe")) _leftFoot = t;
            else if (n.Contains("rightfoot") && !n.Contains("toe")) _rightFoot = t;
        }
    }

    private void LateUpdate()
    {
        if (_leftArm == null || _leftForeArm == null || _rightArm == null || _rightForeArm == null) return;

        // Auto-detect T-Pose: if upper arm is pointing horizontally outward instead of downward!
        Vector3 lArmDir = (_leftForeArm.position - _leftArm.position).normalized;
        Vector3 rArmDir = (_rightForeArm.position - _rightArm.position).normalized;
        bool isTPosed = (Vector3.Dot(lArmDir, Vector3.down) < 0.35f) && (Vector3.Dot(rArmDir, Vector3.down) < 0.35f);

        if (!_forceProcedural && !isTPosed) return;

        _phase += Time.deltaTime * 6.8f;
        float swing = Mathf.Sin(_phase) * 0.35f;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;

        // Lower both arms naturally beside hips + subtle walking swing
        AimBone(_leftArm, _leftForeArm, (Vector3.down - right * 0.16f + fwd * swing).normalized);
        AimBone(_rightArm, _rightForeArm, (Vector3.down + right * 0.16f - fwd * swing).normalized);
        if (_leftHand != null) AimBone(_leftForeArm, _leftHand, (Vector3.down + fwd * (0.14f + swing)).normalized);
        if (_rightHand != null) AimBone(_rightForeArm, _rightHand, (Vector3.down + fwd * (0.14f - swing)).normalized);

        if (_leftUpLeg != null && _leftLeg != null)
            AimBone(_leftUpLeg, _leftLeg, (Vector3.down - fwd * (swing * 1.15f)).normalized);
        if (_rightUpLeg != null && _rightLeg != null)
            AimBone(_rightUpLeg, _rightLeg, (Vector3.down + fwd * (swing * 1.15f)).normalized);
        if (_leftLeg != null && _leftFoot != null)
            AimBone(_leftLeg, _leftFoot, (Vector3.down - fwd * Mathf.Max(0f, swing * 0.8f)).normalized);
        if (_rightLeg != null && _rightFoot != null)
            AimBone(_rightLeg, _rightFoot, (Vector3.down - fwd * Mathf.Max(0f, -swing * 0.8f)).normalized);
    }

    private static void AimBone(Transform bone, Transform child, Vector3 desiredWorldDir)
    {
        Vector3 currentDir = child.position - bone.position;
        if (currentDir.sqrMagnitude < 0.0001f || desiredWorldDir.sqrMagnitude < 0.0001f) return;
        bone.rotation = Quaternion.FromToRotation(currentDir.normalized, desiredWorldDir.normalized) * bone.rotation;
    }
}
