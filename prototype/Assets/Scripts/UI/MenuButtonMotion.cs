using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// マウスホバーとキーボード・パッド選択の両方で拡縮・発光・入力フォーカス枠を駆動する
public class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public Color normal;
    public Color highlighted;
    public Graphic targetGraphic;
    public GameObject focusFrame;
    public float hoverScale = 1.028f;
    public Action onSelected;

    bool hovered, selected;

    void Awake()
    {
        if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
        if (focusFrame != null) focusFrame.SetActive(false);
    }

    void Update()
    {
        bool active = hovered || selected;
        float blend = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (active ? hoverScale : 1f), blend);
        if (targetGraphic != null)
            targetGraphic.color = Color.Lerp(targetGraphic.color, active ? highlighted : normal, blend);
        if (focusFrame != null && focusFrame.activeSelf != active)
            focusFrame.SetActive(active);
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; }
    public void OnPointerExit(PointerEventData e) { hovered = false; }
    public void OnSelect(BaseEventData e)
    {
        selected = true;
        onSelected?.Invoke();
    }
    public void OnDeselect(BaseEventData e) { selected = false; }

    void OnDisable()
    {
        hovered = selected = false;
        transform.localScale = Vector3.one;
        if (targetGraphic != null) targetGraphic.color = normal;
        if (focusFrame != null) focusFrame.SetActive(false);
    }
}
