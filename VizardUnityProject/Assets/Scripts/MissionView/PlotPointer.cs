/*
 ISC License

 Copyright (c) 2026, Recep Suluker

 Permission to use, copy, modify, and/or distribute this software for any
 purpose with or without fee is hereby granted, provided that the above
 copyright notice and this permission notice appear in all copies.

 THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
 WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
 MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
 ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
 WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
 ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
 OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

 */

using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MissionView
{
    /// <summary>Reports the horizontal mouse position over a plot as a fraction from 0 to 1.</summary>
    public class PlotPointer : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerMoveHandler,
        IPointerExitHandler
    {
        public Action<float> Hovered, Picked;
        public Action Left;

        private float Fraction(PointerEventData data)
        {
            RectTransform rect = (RectTransform) transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.enterEventCamera,
                out Vector2 point);
            return rect.rect.width > 0 ? Mathf.Clamp01((point.x - rect.rect.xMin) / rect.rect.width) : 0;
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
            {
                Picked?.Invoke(Fraction(data));
            }
        }

        public void OnDrag(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
            {
                float fraction = Fraction(data);
                Picked?.Invoke(fraction);
                Hovered?.Invoke(fraction);
            }
        }

        public void OnPointerMove(PointerEventData data)
        {
            Hovered?.Invoke(Fraction(data));
        }

        public void OnPointerExit(PointerEventData data)
        {
            Left?.Invoke();
        }
    }
}
