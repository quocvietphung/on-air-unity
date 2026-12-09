using UnityEngine;

namespace StarkeStimmen
{
    /// <summary>
    /// One person on stage or in the audience: an MPFB character with the shared Humanoid animator (states Idle, Talk, Wave,
    /// Interact). The director tells it to talk, to keep a hand up, or to show the marker under the person who has the word.
    /// </summary>
    public sealed class PersonView : MonoBehaviour
    {
        public string personId;
        public string displayName;
        public Animator animator;
        public GameObject marker;

        string state = "Idle";
        float waveTimer;
        float talkUntil;

        public bool HandUp { get; set; }

        public void Talk(float seconds)
        {
            talkUntil = Time.time + seconds;
            Play("Talk");
        }

        public void SetMarker(bool on)
        {
            if (marker != null) marker.SetActive(on);
        }

        void Update()
        {
            if (HandUp)
            {
                waveTimer -= Time.deltaTime;
                if (waveTimer <= 0f)
                {
                    Play("Wave", force: true);
                    waveTimer = 2.4f;
                }

                return;
            }

            if (state == "Talk" && Time.time > talkUntil) Play("Idle");
            if (state == "Wave") Play("Idle");
        }

        void Play(string next, bool force = false)
        {
            if (animator == null || (!force && next == state)) return;
            state = next;
            animator.CrossFadeInFixedTime(next, 0.25f, 0, 0f);
        }
    }
}
