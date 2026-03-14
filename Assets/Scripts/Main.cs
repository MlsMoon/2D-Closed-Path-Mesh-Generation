using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosedPathMeshGeneration.UI
{
    public class Main : MonoBehaviour
    {
        [SerializeField] private string imageSpriteResourcePath = "UI/DrawPoint";
        [SerializeField] private Vector2 imageSize = new Vector2(24f, 24f);

        private static Main instance;
        private UserDrawHandler userDrawHandler;
        private InputAction uiClickAction;

        public static Main GetInstance()
        {
            if (instance != null)
            {
                return instance;
            }

            instance = FindObjectOfType<Main>();
            if (instance == null)
            {
                Debug.LogError("Main.GetInstance: scene has no Main instance.");
            }

            return instance;
        }

        public UserDrawHandler GetUserDrawHandler()
        {
            if (userDrawHandler == null)
            {
                userDrawHandler = new UserDrawHandler(imageSpriteResourcePath, imageSize, uiClickAction);
            }

            return userDrawHandler;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogError("Main only allows one instance, duplicate will be destroyed.");
                Destroy(gameObject);
                return;
            }

            instance = this;
            uiClickAction = ResolveUIClickAction();
            userDrawHandler = new UserDrawHandler(imageSpriteResourcePath, imageSize, uiClickAction);
        }

        private void Update()
        {
            userDrawHandler?.Tick();
        }

        private InputAction ResolveUIClickAction()
        {
            PlayerInput playerInput = FindObjectOfType<PlayerInput>();
            InputAction action = null;

            if (playerInput != null && playerInput.actions != null)
            {
                action = playerInput.actions.FindAction("UI/Click", false);
            }

            if (action == null && InputSystem.actions != null)
            {
                action = InputSystem.actions.FindAction("UI/Click", false);
            }

            if (action == null)
            {
                Debug.LogError("Main: cannot find Input System action 'UI/Click'.");
                return null;
            }

            if (!action.enabled)
            {
                action.Enable();
            }

            return action;
        }
    }
}
