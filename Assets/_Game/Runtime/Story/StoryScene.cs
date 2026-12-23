using System;
using UnityEngine;
using UnityEngine.Video;

namespace GuardianOfDawn
{
    // One story scene (GDD 7.7): a chapter card, then still pages, each a picture that pans slowly, an optional
    // moving portrait over it and a few lines of text in the voice of the Dawnhold research files. Played by
    // StoryPlayer; which scene plays when is StoryLibrary's.
    //
    // Make one with Create > Guardian Of Dawn > Story Scene, fill the pages in the Inspector, then list it in
    // Resources/StoryLibrary.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Story Scene", fileName = "Story Scene")]
    public class StoryScene : ScriptableObject
    {
        [Serializable]
        public class Page
        {
            [Tooltip("The picture behind the page, filling the screen and panning slowly. Empty: the previous page's.")]
            public Texture2D backdrop;
            [Tooltip("Optional: a portrait strip (square frames side by side, like the wax intro portraits), played in the middle.")]
            public Texture2D portrait;
            [Tooltip("The small amber line over the text, e.g. \"HỒ SƠ C-01\".")]
            public string caption = "";
            [TextArea(2, 6)] public string text = "";
        }

        [Tooltip("The kicker of the chapter card, e.g. \"CHƯƠNG 1 · NGOẠI Ô\".")]
        [SerializeField] private string chapter = "";
        [Tooltip("The chapter's name, big on its card, e.g. \"Còn ai trong đó?\".")]
        [SerializeField] private string title = "";
        [SerializeField] private Page[] pages = new Page[0];
        [Tooltip("Optional: a film played full screen instead of the card and the pages (its captions burnt in). "
            + "The pages stay as the fallback if it cannot play.")]
        [SerializeField] private VideoClip video;

        public string Chapter => this.chapter;
        public string Title => this.title;
        public Page[] Pages => this.pages;
        public VideoClip Video => this.video;
        public bool IsEmpty => this.video == null && (this.pages == null || this.pages.Length == 0);
    }
}
