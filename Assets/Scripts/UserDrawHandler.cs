using System.Collections.Generic;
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
        private readonly MeshGenHandler meshGenHandler;

        private bool isDrawing;
        private bool ignoreNextClick;
        private Sprite cachedSprite;
        private string lastSkipReason;

        private readonly List<Vector2> drawnPoints = new List<Vector2>();
        private readonly List<GameObject> spawnedPointObjects = new List<GameObject>();

        public UserDrawHandler(string imageSpriteResourcePath, Vector2 imageSize, InputAction clickAction, MeshGenHandler meshGenHandler)
        {
            this.imageSpriteResourcePath = imageSpriteResourcePath;
            this.imageSize = imageSize;
            this.clickAction = clickAction;
            this.meshGenHandler = meshGenHandler;
        }

        public void StartDraw()
        {
            isDrawing = true;
            ignoreNextClick = true; // prevent the StartDraw button click from becoming the first point
            lastSkipReason = null;
            Debug.Log($"UserDrawHandler.StartDraw: drawing enabled. spritePath={imageSpriteResourcePath}, imageSize={imageSize}");
        }

        public void EndDraw()
        {
            isDrawing = false;
            ignoreNextClick = false;
            lastSkipReason = null;
            Debug.Log("UserDrawHandler.EndDraw: drawing disabled.");
        }

        public void ClearDrawnPoints()
        {
            drawnPoints.Clear();
            meshGenHandler?.Clear();
            ClearSpawnedPointObjects();
            ignoreNextClick = true;
            Debug.Log("UserDrawHandler.ClearDrawnPoints: all points cleared.");
        }

        // UI button / 外部入口：清空当前绘制点与对应生成 Mesh
        public void ClearDraw()
        {
            ClearDrawnPoints();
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

            if (ignoreNextClick)
            {
                ignoreNextClick = false;
                LogSkipReason("ignoring first click after StartDraw/ClearDrawnPoints.");
                return;
            }

            MainPanel mainPanel = MainPanel.GetInstance();
            if (mainPanel == null)
            {
                LogSkipReason("MainPanel instance is null.");
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                LogSkipReason("pointer is over UI.");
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

            // 把屏幕点投影到网格平面上，再转成 meshParent 的局部坐标给网格生成器使用。
            Vector2 meshLocalPoint = ScreenPointToMeshLocalPoint(screenPosition);
            drawnPoints.Add(meshLocalPoint);

            if (drawnPoints.Count > 3)
            {
                meshGenHandler?.Generate(drawnPoints);
            }
        }

        private Vector2 CreatePointImage(RectTransform parent, Vector2 screenPos)
        {
            if (parent == null)
            {
                Debug.LogError("UserDrawHandler.CreatePointImage: MainPanel requires RectTransform.");
                return Vector2.zero;
            }
            GameObject pointObject = new GameObject("DrawPoint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pointObject.transform.SetParent(parent, false);
            spawnedPointObjects.Add(pointObject);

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

            return localPoint;
        }

        private void ClearSpawnedPointObjects()
        {
            for (int i = 0; i < spawnedPointObjects.Count; i++)
            {
                if (spawnedPointObjects[i] != null)
                {
                    Object.Destroy(spawnedPointObjects[i]);
                }
            }
            spawnedPointObjects.Clear();
        }

        private Vector2 ScreenPointToMeshLocalPoint(Vector2 screenPos)
        {
            if (meshGenHandler == null)
            {
                return Vector2.zero;
            }

            Transform meshParent = meshGenHandler.MeshParent;
            if (meshParent == null)
            {
                return Vector2.zero;
            }

            // 用主相机把屏幕点射线投影到 meshParent 的平面上。
            // “忽略相机深度轴”在这里体现为：不使用 ScreenToWorldPoint 的 z 输入，
            // 而是与 meshParent 的平面求交，得到一个固定平面的世界点。
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("UserDrawHandler.ScreenPointToMeshLocalPoint: Camera.main is null.");
                return Vector2.zero;
            }

            Ray ray = cam.ScreenPointToRay(screenPos);
            Plane plane = new Plane(meshParent.forward, meshParent.position);

            if (!plane.Raycast(ray, out float enter))
            {
                return Vector2.zero;
            }

            Vector3 worldPoint = ray.GetPoint(enter);
            Vector3 localPoint = meshParent.InverseTransformPoint(worldPoint);
            return new Vector2(localPoint.x, localPoint.y);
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
