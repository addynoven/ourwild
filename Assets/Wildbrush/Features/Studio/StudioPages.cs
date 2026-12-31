using System;
using UnityEngine.InputSystem;

namespace Wildbrush.Studio
{
    /// <summary>A full-screen page of the studio. The world stays drawn behind it, darkened and holding still.</summary>
    public interface IStudioPage
    {
        void Open(StudioScreen studio);
        void Close();
        /// <summary>Once a frame while open, for the pointer and the keys. False closes the page.</summary>
        bool Tick(Keyboard keys, Mouse mouse);
        /// <summary>From OnGUI: draw the page.</summary>
        void Draw();
        /// <summary>True while words are being typed: then letters are the page's, and only Esc closes it.</summary>
        bool Typing { get; }
    }

    /// <summary>
    /// What fills the studio's empty places. Each is set by its own file, before the game starts:
    /// <c>[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]</c>.
    /// An empty place shows no button and takes no key.
    /// </summary>
    public static class StudioPages
    {
        /// <summary>Key M, painting and walking.</summary>
        public static Func<IStudioPage> Map;
        /// <summary>Key B, painting only.</summary>
        public static Func<IStudioPage> BrushMaker;
        /// <summary>Key J, painting only: go on with an adventure or begin a new one.</summary>
        public static Func<IStudioPage> Adventure;
        /// <summary>Key G, painting only: the maker's cards. (N is the mute key.)</summary>
        public static Func<IStudioPage> Cards;
    }

    /// <summary>A page that can ask for a new world: the phone's menu opens it straight on that.</summary>
    public interface IWorldChooser
    {
        void ChooseWorld();
    }
}
