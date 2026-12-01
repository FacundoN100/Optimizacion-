using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TutorialManager : MonoBehaviour
{
    [SerializeField] private Sprite[] sprites;
    [SerializeField] private Image image;
    [SerializeField] private Canvas canvas;
    [SerializeField] private PauseMenu pauseMenu;
    [SerializeField] private Button pauseButton;

    private IGameplayControl gameplay;
    private int currentIndex;

    private void Awake()
    {
        gameplay = ServiceLocator.Get<IGameplayControl>();

        if (sprites.Length > 0 && image != null)
        {
            image.sprite = sprites[currentIndex];
        }

        if (pauseMenu != null && pauseMenu.IsConfigured)
        {
            pauseMenu.Initialize(ServiceLocator.Get<IGameAudio>());
            if (pauseButton != null)
            {
                pauseButton.gameObject.SetActive(false);
                pauseButton.onClick.AddListener(TogglePauseFromButton);
            }
        }
    }

    public void TogglePause(InputAction.CallbackContext context)
    {

        if (context.performed) TogglePauseFromButton();
    }

    private void TogglePauseFromButton()
    {
        if (!canvas.enabled && gameplay.CanPause && pauseMenu != null && pauseMenu.IsConfigured)
            pauseMenu.TogglePause();
    }

    public void NextImage()
    {
        if (!canvas.enabled) return;
        if (currentIndex < sprites.Length - 1)
        {
            currentIndex++;
            image.sprite = sprites[currentIndex];
        }
        else
        {
            canvas.enabled = false;
            gameplay.BeginRace();
            if (pauseButton != null) pauseButton.gameObject.SetActive(true);
        }
    }

    public void PreviousImage()
    {
        if (currentIndex > 0)
        {
            currentIndex--;
            image.sprite = sprites[currentIndex];
        }
    }

    private void OnDestroy()
    {
        if (pauseButton != null) pauseButton.onClick.RemoveListener(TogglePauseFromButton);
        pauseMenu?.Dispose();
    }
}
