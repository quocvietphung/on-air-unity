using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// A sitting pose for the MPFB people, made from Humanoid muscles because the CC0 clips have no sitting clip. The values
    /// were measured with SitProbe on Kaelen_Voss: "Upper Leg Front-Back" -0.6 puts the thigh level, "Lower Leg Stretch" 0
    /// bends the knee about 90 degrees, so the shin hangs straight down. A second animator layer with a legs-only mask plays
    /// it under every upper-body state (idle, talk, raised hand), and the person is lowered so the hips rest on the seat.
    /// </summary>
    public static class SitPose
    {
        const string ClipPath = "Assets/StarkeStimmen/Animation/Sit.anim";
        const string MaskPath = "Assets/StarkeStimmen/Animation/Legs.mask";

        /// <summary>Standing hip height (about 0.95 m) minus seat height (about 0.47 m).</summary>
        public const float RootDrop = -0.48f;

        static readonly (string muscle, float value)[] Muscles =
        {
            ("Left Upper Leg Front-Back", -0.6f), ("Right Upper Leg Front-Back", -0.6f),
            ("Left Upper Leg In-Out", 0.08f), ("Right Upper Leg In-Out", 0.08f),
            ("Left Lower Leg Stretch", 0f), ("Right Lower Leg Stretch", 0f),
            ("Left Foot Up-Down", 0.1f), ("Right Foot Up-Down", 0.1f),
        };

        public static void AddLayer(AnimatorController controller)
        {
            AnimationClip clip = Clip();
            AvatarMask mask = Mask();
            controller.AddLayer("Sit");
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer sit = layers[layers.Length - 1];
            sit.defaultWeight = 1f;
            sit.avatarMask = mask;
            sit.blendingMode = AnimatorLayerBlendingMode.Override;
            AnimatorState state = sit.stateMachine.AddState("Sit");
            state.motion = clip;
            sit.stateMachine.defaultState = state;
            controller.layers = layers;
        }

        /// <summary>Bends the legs of an already posed person (used by the capture, which samples one clip at a time).</summary>
        public static void Apply(Animator animator)
        {
            // SetHumanPose also places the body; keep the hips where the sampled clip put them and only bend the legs.
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 hipPosition = hips.position;
            Quaternion hipRotation = hips.rotation;
            var handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            foreach ((string muscle, float value) in Muscles) pose.muscles[Array.IndexOf(HumanTrait.MuscleName, muscle)] = value;
            handler.SetHumanPose(ref pose);
            handler.Dispose();
            hips.SetPositionAndRotation(hipPosition, hipRotation);
        }

        static AnimationClip Clip()
        {
            AssetDatabase.DeleteAsset(ClipPath);
            var clip = new AnimationClip { name = "Sit" };
            foreach ((string muscle, float value) in Muscles)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), AnimationCurve.Constant(0f, 1f, value));
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, ClipPath);
            return clip;
        }

        static AvatarMask Mask()
        {
            AssetDatabase.DeleteAsset(MaskPath);
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, true);
            AssetDatabase.CreateAsset(mask, MaskPath);
            return mask;
        }
    }
}
