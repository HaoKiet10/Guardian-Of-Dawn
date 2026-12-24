using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace GuardianOfDawn.UI
{
    // Plays the looping title film over the painted still behind the main menu. The still (the film's
    // first frame) stays visible until the film has a frame to show, and again if the film fails, so the
    // menu never flashes black. Silent: the menu music plays on its own.
    [RequireComponent(typeof(RawImage))]
    public class BackdropVideo : MonoBehaviour
    {
        [SerializeField] private VideoClip clip;

        private RawImage view;
        private VideoPlayer player;
        private RenderTexture target;

        private void Awake()
        {
            this.view = this.GetComponent<RawImage>();
            this.view.enabled = false;
            if (this.clip == null) return;

            this.target = new RenderTexture((int)this.clip.width, (int)this.clip.height, 0) { name = "Title backdrop video" };
            this.view.texture = this.target;

            this.player = this.gameObject.AddComponent<VideoPlayer>();
            this.player.playOnAwake = false;
            this.player.isLooping = true;
            this.player.skipOnDrop = true;
            this.player.source = VideoSource.VideoClip;
            this.player.clip = this.clip;
            this.player.audioOutputMode = VideoAudioOutputMode.None;
            this.player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            this.player.renderMode = VideoRenderMode.RenderTexture;
            this.player.targetTexture = this.target;
            this.player.sendFrameReadyEvents = true;
            this.player.frameReady += this.OnFirstFrame;
            this.player.errorReceived += (_, _) => this.view.enabled = false;
            // Play prepares the clip first; the still covers the wait.
            this.player.Play();
        }

        private void OnFirstFrame(VideoPlayer source, long frame)
        {
            this.view.enabled = true;
            source.frameReady -= this.OnFirstFrame;
            source.sendFrameReadyEvents = false;
        }

        private void OnDestroy()
        {
            if (this.player != null) this.player.Stop();
            if (this.target != null)
            {
                this.target.Release();
                Destroy(this.target);
            }
        }
    }
}
