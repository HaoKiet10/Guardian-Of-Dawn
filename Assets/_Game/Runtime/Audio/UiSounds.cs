using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GuardianOfDawn
{
    // Click, hover and "not allowed" sounds for every uGUI control, with no listener on any Button.
    // It asks the EventSystem what is under the mouse, the same raycast the UI itself uses, so buttons
    // that the HUD copies at runtime (build bar, research rows, squad cards) and the pause and end
    // screens are all covered without anyone registering them. A press on a disabled control
    // (a structure you can't afford, research already done) buzzes instead of clicking.
    internal sealed class UiSounds
    {
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private PointerEventData pointer;
        private EventSystem pointerOwner;
        private Selectable hovered;
        private Vector2 lastPosition = new Vector2(float.NaN, float.NaN);

        public void Tick(SfxPool sfx)
        {
            EventSystem events = EventSystem.current;
            Mouse mouse = Mouse.current;
            if (events == null || mouse == null)
            {
                this.hovered = null;
                return;
            }

            Vector2 position = mouse.position.ReadValue();
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            // Raycast only when something could have changed: the mouse moved or was pressed.
            if (!pressed && position == this.lastPosition) return;
            this.lastPosition = position;

            Selectable under = SelectableAt(events, position);
            if (pressed)
            {
                if (under != null) sfx.Play(under.IsInteractable() ? Sfx.UiClick : Sfx.UiDenied);
            }
            else if (under != null && under != this.hovered && under.IsInteractable())
            {
                sfx.Play(Sfx.UiHover);
            }
            this.hovered = under;
        }

        private Selectable SelectableAt(EventSystem events, Vector2 position)
        {
            if (this.pointer == null || this.pointerOwner != events)
            {
                this.pointer = new PointerEventData(events);
                this.pointerOwner = events;
            }
            this.pointer.position = position;
            this.hits.Clear();
            events.RaycastAll(this.pointer, this.hits);
            // The topmost hit is what the click goes to; a label or icon on a button finds the button above it.
            return this.hits.Count > 0 && this.hits[0].gameObject != null
                ? this.hits[0].gameObject.GetComponentInParent<Selectable>()
                : null;
        }
    }
}
