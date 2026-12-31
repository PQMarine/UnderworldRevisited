using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// PLACING PICTURES ON THE SECOND GAME'S CLASSIC FRAME: groups, images and text lines at the original's columns and rows
    /// (320 x 200, top down), and sprites one unit a pixel. Pure helpers of the frame's parts (UWClassicHudUw2); the pictures
    /// themselves are UWHudPicturesUw2's.
    /// </summary>
    internal static class UWHudKitUw2
    {
        /// <summary>A text's top row for the original's y counted up.</summary>
        internal static float Row(int y) => UWUiFit.FrameHeight - 1 - y;

        /// <summary>A group of images at a column and row (top down) of its parent, anchored at its top left.</summary>
        internal static RectTransform CreateGroup(RectTransform parent, string name, float left, float top, float width, float height)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);

            return rect;
        }

        /// <summary>A line of text's image at a group's column and row, hidden until it has a text (UWHudPicturesUw2.SetText).</summary>
        internal static RawImage TextImage(RectTransform parent, string name, float left, float top)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);

            RawImage image = uiObject.GetComponent<RawImage>();

            image.raycastTarget = false;
            image.enabled = false;

            return image;
        }

        internal static Sprite WholeSprite(Texture2D texture)
        {
            return texture != null ? PartSprite(texture, 0, 0, texture.width, texture.height) : null;
        }

        /// <summary>A part of a picture as a sprite, the rectangle counted from the picture's top.</summary>
        internal static Sprite PartSprite(Texture2D texture, int x, int top, int width, int height)
        {
            return Sprite.Create(texture, new Rect(x, texture.height - top - height, width, height), new Vector2(0.5f, 0.5f), 1f);
        }

        internal static float SpriteWidth(Sprite sprite)
        {
            return sprite != null ? sprite.rect.width : 1f;
        }

        internal static float SpriteHeight(Sprite sprite)
        {
            return sprite != null ? sprite.rect.height : 1f;
        }

        /// <summary>An image in a group at the group's column and row.</summary>
        internal static Image ImageIn(RectTransform parent, string name, float left, float top, float width, float height, Sprite sprite)
        {
            Image image = UWUiKit.CreateFrameImage(parent, name, left, -top, width, height, Color.white);

            image.sprite = sprite;
            image.enabled = sprite != null;

            return image;
        }

        /// <summary>Places an image at a column and row with its sprite's own size.</summary>
        internal static void Place(Image image, Sprite sprite, float left, float top)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;

            if (sprite == null)
                return;

            // In the original's pixels: a scaled picture (the weapon with the sprites' xBR) has as many pixels per unit as its scale.
            UWUiKit.SetRect(image.rectTransform, left, -top, sprite.rect.width / sprite.pixelsPerUnit, sprite.rect.height / sprite.pixelsPerUnit);
        }
    }
}
