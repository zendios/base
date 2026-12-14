using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One tile of the garage list (prefab UIGarageItem): thumbnail and name; a locked item is dimmed under a lock. The tile
/// the player is looking at is highlighted and a little bigger than the others.
/// </summary>
public class UIGarageItem : MonoBehaviour
{
    private const float SelectedScale = 1.1f;
    private const float NormalScale = 0.9f;

    [SerializeField] private Button button;
    [Tooltip("The part that grows when the tile is selected.")]
    [SerializeField] private RectTransform face;
    [SerializeField] private Image thumbnail;
    [SerializeField] private TMP_Text nameText;
    [Tooltip("Shown on the tile the player is looking at.")]
    [SerializeField] private GameObject highlight;
    [SerializeField] private GameObject lockMark;

    /// <summary>The player tapped this tile.</summary>
    public Action<UIGarageItem> OnClicked { get; set; }

    private void Awake() => button.onClick.AddListener(() => OnClicked?.Invoke(this));

    private void OnDestroy() => face.DOKill();

    public void Set(SampleGarageItem item, GarageItemState state)
    {
        bool isLocked = state == GarageItemState.Locked;
        nameText.text = item.name.ToUpperInvariant();
        thumbnail.color = isLocked ? Color.Lerp(item.color, Color.black, 0.5f) : item.color;
        lockMark.SetActive(isLocked);
    }

    public void SetSelected(bool isSelected)
    {
        highlight.SetActive(isSelected);
        face.DOKill();
        face.DOScale(isSelected ? SelectedScale : NormalScale, isSelected ? 0.25f : 0.125f).SetUpdate(true);
    }

    /// <summary>Selected or not, without the animation: for a tile that was just filled.</summary>
    public void SetSelectedInstant(bool isSelected)
    {
        highlight.SetActive(isSelected);
        face.DOKill();
        face.localScale = Vector3.one * (isSelected ? SelectedScale : NormalScale);
    }
}
