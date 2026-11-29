using UnityEngine;

/// Corps humanoïde Quaternius d'un PNJ (Ultimate Modular Men/Women, rig Humanoid) animé par la
/// Universal Animation Library. Posé sur le même objet que l'Animator pour recevoir OnAnimatorIK.
/// L'état logique (posture, mains, unstance...) reste dans Npc : ici on ne fait que le montrer.
public class NpcAvatar : MonoBehaviour
{
    public Animator anim;
    public Transform handL, handR, hips, head, chest;
    public Transform anchorL, anchorR, beltAnchor;
    public string current = "";
    public Vector3 baseScale = Vector3.one; // échelle propre de la racine FBX
    bool repeat;

    // IK (regard + mains) : pilotées chaque image par Npc
    public Vector3? lookAt;
    public float lookW;
    public Vector3 rhTarget, lhTarget; public float rhW, lhW;

    public static NpcAvatar Create(string modelPath, Transform parent, float scale)
    {
        var go = Q.Spawn(modelPath, parent, Vector3.zero, 0, scale);
        if (!go) return null;
        var av = go.AddComponent<NpcAvatar>();
        av.baseScale = go.transform.localScale / Mathf.Max(0.0001f, scale);
        av.anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        av.anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Q/Ctrl/Humanoid");
        av.anim.applyRootMotion = false;
        av.anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = false; r.gameObject.layer = Layers.Npc; }
        av.handL = av.anim.GetBoneTransform(HumanBodyBones.LeftHand);
        av.handR = av.anim.GetBoneTransform(HumanBodyBones.RightHand);
        av.hips = av.anim.GetBoneTransform(HumanBodyBones.Hips);
        av.head = av.anim.GetBoneTransform(HumanBodyBones.Head);
        av.chest = av.anim.GetBoneTransform(HumanBodyBones.Chest) ?? av.anim.GetBoneTransform(HumanBodyBones.Spine);
        av.anchorL = av.MakeGrip(av.handL, HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftMiddleProximal, "Prise G");
        av.anchorR = av.MakeGrip(av.handR, HumanBodyBones.RightThumbProximal, HumanBodyBones.RightMiddleProximal, "Prise D");
        av.beltAnchor = new GameObject("Ceinture (os)").transform;
        av.beltAnchor.SetParent(av.hips ? av.hips : go.transform, false);
        av.beltAnchor.position = go.transform.position + go.transform.up * 0.95f * scale + go.transform.right * 0.2f * scale - go.transform.forward * 0.05f * scale;
        av.beltAnchor.rotation = Quaternion.LookRotation(-go.transform.up, go.transform.forward);
        Unscale(av.beltAnchor);
        return av;
    }

    /// Les os du rig Quaternius portent une échelle ×100 (FBX en cm) : la prise est ramenée à l'échelle 1 (mètres)
    /// pour que les objets tenus gardent leur taille réelle.
    static void Unscale(Transform g)
    {
        var p = g.parent ? g.parent.lossyScale : Vector3.one;
        float k = (Mathf.Abs(p.x) + Mathf.Abs(p.y) + Mathf.Abs(p.z)) / 3f;
        if (k > 0.0001f) g.localScale = Vector3.one / k;
    }

    /// Point de prise : z = direction du pouce (lame qui sort du poing), y = direction des doigts.
    Transform MakeGrip(Transform hand, HumanBodyBones thumb, HumanBodyBones middle, string name)
    {
        var g = new GameObject(name).transform;
        if (!hand) { g.SetParent(transform, false); return g; }
        g.SetParent(hand, false);
        var th = anim.GetBoneTransform(thumb); var mid = anim.GetBoneTransform(middle);
        Vector3 fingers = mid ? (mid.position - hand.position) : hand.up * 0.08f;
        Vector3 thumbDir = th ? (th.position - hand.position) : hand.forward * 0.05f;
        var t = Vector3.ProjectOnPlane(thumbDir, fingers.normalized).normalized;
        if (t.sqrMagnitude < 0.01f) t = hand.forward;
        g.position = hand.position + fingers * 0.85f;
        g.rotation = Quaternion.LookRotation(t, fingers.normalized);
        Unscale(g);
        return g;
    }

    /// Change d'état d'animation (fondu). repeat = rejouer un clip non bouclé (coups de hache, de marteau...).
    public void Play(string state, bool rep = false, float fade = 0.18f)
    {
        if (!anim || !anim.isActiveAndEnabled) return;
        if (state == current)
        {
            if (rep && !anim.IsInTransition(0))
            {
                var info = anim.GetCurrentAnimatorStateInfo(0);
                if (info.normalizedTime >= 0.98f) anim.Play(state, 0, 0);
            }
            return;
        }
        current = state; repeat = rep;
        anim.CrossFadeInFixedTime(state, fade, 0);
    }

    void OnAnimatorIK(int layer)
    {
        if (!anim) return;
        if (lookAt.HasValue && lookW > 0) { anim.SetLookAtWeight(lookW, 0.25f, 0.85f, 1f, 0.6f); anim.SetLookAtPosition(lookAt.Value); }
        else anim.SetLookAtWeight(0);
        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, rhW);
        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, lhW);
        if (rhW > 0) anim.SetIKPosition(AvatarIKGoal.RightHand, rhTarget);
        if (lhW > 0) anim.SetIKPosition(AvatarIKGoal.LeftHand, lhTarget);
    }
}
