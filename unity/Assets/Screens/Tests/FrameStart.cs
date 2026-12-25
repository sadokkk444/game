// Runs something at the start of a frame, before the map and the screens: there a real match hands over the server's messages (GameClient).
using System;
using UnityEngine;

namespace Game.Screens.Tests
{
    [DefaultExecutionOrder(-1000)]
    internal sealed class FrameStart : MonoBehaviour
    {
        public Action Next;

        private void Update()
        {
            var act = Next;
            Next = null;
            act?.Invoke();
        }
    }
}
