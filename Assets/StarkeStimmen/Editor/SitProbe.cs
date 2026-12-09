using UnityEditor;
using UnityEngine;

namespace StarkeStimmen.EditorTools
{
    /// <summary>Prints where knee and foot end up for candidate leg muscle values, to find the signs of a sitting pose.</summary>
    public static class SitProbe
    {
        public static void Run()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterImport.Dir + "Kaelen_Voss.fbx");
            GameObject go = Object.Instantiate(model);
            Animator animator = go.GetComponent<Animator>();
            var handler = new HumanPoseHandler(animator.avatar, go.transform);
            int thigh = System.Array.IndexOf(HumanTrait.MuscleName, "Left Upper Leg Front-Back");
            int knee = System.Array.IndexOf(HumanTrait.MuscleName, "Left Lower Leg Stretch");
            Debug.Log("[SitProbe] muscles " + thigh + " " + knee + " limits thigh " + HumanTrait.GetMuscleDefaultMin(thigh) + ".." + HumanTrait.GetMuscleDefaultMax(thigh) + " knee " + HumanTrait.GetMuscleDefaultMin(knee) + ".." + HumanTrait.GetMuscleDefaultMax(knee));
            foreach (float t in new[] { -1f, 0f, 1f })
            foreach (float k in new[] { -1f, 0f, 1f })
            {
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = 0;
                pose.muscles[thigh] = t;
                pose.muscles[knee] = k;
                handler.SetHumanPose(ref pose);
                Vector3 hip = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                Vector3 kn = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position;
                Vector3 ft = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                Vector3 f = go.transform.forward;
                Debug.Log("[SitProbe] thigh " + t + " knee " + k + " | knee fwd " + Vector3.Dot(kn - hip, f).ToString("F2") + " up " + (kn.y - hip.y).ToString("F2") + " | foot fwd " + Vector3.Dot(ft - hip, f).ToString("F2") + " up " + (ft.y - hip.y).ToString("F2") + " | hip y " + hip.y.ToString("F2"));
            }

            Object.DestroyImmediate(go);
        }
    }
}
