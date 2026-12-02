using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;

// マウスホバーとキーボード・パッド選択の両方で拡縮・発光・入力フォーカス枠を駆動する
// 選択時はバネで弾むポップと光沢スイープ、決定時は押し込みと効果音で手触りのある反応を返す
public class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
    IPointerDownHandler, IPointerClickHandler, ISubmitHandler
{
    public Color normal;
    public Color highlighted;
    public Graphic targetGraphic;
    public GameObject focusFrame;
    public float hoverScale = 1.028f;
    public Action onSelected;
    public bool selectOnHover;
    public bool playSounds = true;
    public bool useShine = true;
    public UiSfx.Kind clickSound = UiSfx.Kind.Confirm;
    public Color shineColor = new Color(1f, 1f, 1f, .38f);

    bool hovered, selected, wasActive;
    float spring, springVelocity, focusIntro;
    UiShine shine;
    CanvasGroup focusGroup;
    Selectable selectable;

    void Awake()
    {
        if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
        selectable = GetComponent<Selectable>();
        if (focusFrame != null)
        {
            focusGroup = focusFrame.GetComponent<CanvasGroup>();
            if (focusGroup == null) focusGroup = focusFrame.AddComponent<CanvasGroup>();
            focusGroup.blocksRaycasts = false;
            focusFrame.SetActive(false);
        }
    }

    void Update()
    {
        bool active = hovered || selected;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        float blend = 1f - Mathf.Exp(-14f * dt);

        // 減衰バネ：選択で膨らみ、決定で押し込まれてから元に戻る
        springVelocity += (-420f * spring - 20f * springVelocity) * dt;
        spring += springVelocity * dt;

        float baseScale = active ? hoverScale : 1f;
        float current = transform.localScale.x - spring;
        float next = Mathf.Lerp(current, baseScale, blend) + spring;
        transform.localScale = Vector3.one * next;

        if (targetGraphic != null)
            targetGraphic.color = Color.Lerp(targetGraphic.color, active ? highlighted : normal, blend);

        if (focusFrame != null)
        {
            if (active != wasActive)
            {
                focusFrame.SetActive(active);
                focusIntro = 0f;
            }
            if (active)
            {
                // 四隅レティクルが外側から吸い付くように収束し、その後ゆっくり呼吸する
                focusIntro = Mathf.Min(1f, focusIntro + dt / .2f);
                float intro = UiMotion.EaseOutCubic(focusIntro);
                float breathe = 1f + Mathf.Sin(Time.unscaledTime * 4.2f) * .012f;
                focusFrame.transform.localScale = Vector3.one * (Mathf.Lerp(1.16f, 1f, intro) * breathe);
                if (focusGroup != null) focusGroup.alpha = intro;
            }
        }
        wasActive = active;
    }

    UiShine Shine()
    {
        if (!useShine) return null;
        if (shine == null) shine = UiShine.Attach((RectTransform)transform, shineColor);
        return shine;
    }

    public void Pop(float strength = 1f)
    {
        springVelocity += 2.6f * strength;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        if (selectOnHover && EventSystem.current != null && (selectable == null || selectable.IsInteractable()))
        {
            if (EventSystem.current.currentSelectedGameObject != gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
        else if (playSounds && !selected) UiSfx.Play(UiSfx.Kind.Move, .7f);
        if (!selectOnHover) Shine()?.Play();
    }

    public void OnPointerExit(PointerEventData e) { hovered = false; }

    public void OnSelect(BaseEventData e)
    {
        selected = true;
        Pop(.8f);
        Shine()?.Play();
        if (playSounds) UiSfx.Play(UiSfx.Kind.Move);
        onSelected?.Invoke();
    }

    public void OnDeselect(BaseEventData e) { selected = false; }

    public void OnPointerDown(PointerEventData e)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        springVelocity -= 2.2f;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        Pressed();
    }

    public void OnSubmit(BaseEventData e)
    {
        springVelocity -= 2.4f;
        Pressed();
    }

    void Pressed()
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        springVelocity += 1.2f;
        transform.DOKill(true);
        transform.DOPunchScale(new Vector3(0.085f, -0.06f, 0f), 0.22f, 6, 0.55f).SetUpdate(true);
        Shine()?.Play();
        if (playSounds) UiSfx.Play(clickSound);
    }

    void OnDisable()
    {
        transform.DOKill();
        hovered = selected = wasActive = false;
        spring = springVelocity = 0f;
        transform.localScale = Vector3.one;
        if (targetGraphic != null) targetGraphic.color = normal;
        if (focusFrame != null) focusFrame.SetActive(false);
    }
}
