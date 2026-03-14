using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ClosedPathMeshGeneration.UI
{
    public class UserDrawHandler
    {
        private readonly string imageSpriteResourcePath;
        private readonly Vector2 imageSize;
        private readonly InputAction clickAction;

        private bool isDrawing;
        private Sprite cachedSprite;
        private string lastSkipReason;

        public UserDrawHandler(string imageSpriteResourcePath, Vector2 imageSize, InputAction clickAction)
        {
            this.imageSpriteResourcePath = imageSpriteResourcePath;
            this.imageSize = imageSize;
            this.clickAction = clickAction;
        }

        public void StartDraw()
        {
            isDrawing = true;
            lastSkipReason = null;
            Debug.Log($"UserDrawHandler.StartDraw: drawing enabled. spritePath={imageSpriteResourcePath}, imageSize={imageSize}");
        }

        public void EndDraw()
        {
            isDrawing = false;
            lastSkipReason = null;
            Debug.Log("UserDrawHandler.EndDraw: drawing disabled.");
        }

        public void Tick()
        {
            if (!isDrawing)
            {
                return;
            }
            
            if (clickAction == null)
            {
                LogSkipReason("clickAction is null.");
                return;
            }

            bool wasPressed = clickAction.WasPressedThisFrame();
            bool wasPerformed = clickAction.WasPerformedThisFrame();
            if (!wasPressed && !wasPerformed)
            {
                return;
            }

            lastSkipReason = null;
            // Debug.Log($"UserDrawHandler.Tick: click detected. action={clickAction.name}, phase={clickAction.phase}, wasPressed={wasPressed}, wasPerformed={wasPerformed}");

            MainPanel mainPanel = MainPanel.GetInstance();
            if (mainPanel == null)
            {
                LogSkipReason("MainPanel instance is null.");
                return;
            }

            if (Pointer.current == null)
            {
                LogSkipReason("Pointer.current is null.");
                return;
            }

            Vector2 screenPosition = Pointer.current.position.ReadValue();
            // Debug.Log($"UserDrawHandler.Tick: creating point at screenPosition={screenPosition}");
            CreatePointImage(mainPanel.transform as RectTransform, screenPosition);
        }

        private void CreatePointImage(RectTransform parent, Vector2 screenPos)
        {
            if (parent == null)
            {
                Debug.LogError("UserDrawHandler.CreatePointImage: MainPanel requires RectTransform.");
                return;
            }
            GameObject pointObject = new GameObject("DrawPoint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pointObject.transform.SetParent(parent, false);

            RectTransform pointRect = pointObject.GetComponent<RectTransform>();
            pointRect.sizeDelta = imageSize;

            Canvas canvas = parent.GetComponentInParent<Canvas>();
            Camera uiCamera = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                uiCamera = canvas.worldCamera;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, uiCamera, out Vector2 localPoint);
            pointRect.anchoredPosition = localPoint;

            Image image = pointObject.GetComponent<Image>();
            image.sprite = GetOrLoadSprite();
            image.color = Color.white;

            Debug.Log($"UserDrawHandler.CreatePointImage: point created. screenPos={screenPos}, " +
                      $"localPoint={localPoint}, " +
                      $"parent={parent.name}, " +
                      $"canvas={canvas?.name ?? "null"}, " +
                      $"camera={(uiCamera != null ? uiCamera.name : "null")}," +
                      $"sprite={(image.sprite != null ? image.sprite.name : "null")}");
        }

        private Sprite GetOrLoadSprite()
        {
            if (cachedSprite != null)
            {
                return cachedSprite;
            }

            cachedSprite = Resources.Load<Sprite>(imageSpriteResourcePath);
            if (cachedSprite != null)
            {
                Debug.Log($"UserDrawHandler.GetOrLoadSprite: loaded sprite from Resources path '{imageSpriteResourcePath}'.");
                return cachedSprite;
            }

            Debug.LogWarning($"UserDrawHandler.GetOrLoadSprite: sprite not found at Resources path '{imageSpriteResourcePath}', using generated white sprite.");
            Texture2D whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTexture.SetPixel(0, 0, Color.white);
            whiteTexture.Apply();
            cachedSprite = Sprite.Create(whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            return cachedSprite;
        }

        private void LogSkipReason(string reason)
        {
            if (lastSkipReason == reason)
            {
                return;
            }

            lastSkipReason = reason;
            Debug.LogWarning($"UserDrawHandler.Tick: draw skipped because {reason}");
        }
    }
}
