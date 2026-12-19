// 잠깐 떴다가 서서히 사라지는 알림. 조립기가 Goal과 Toast에 붙인다. 글자를 바꾼 뒤 Show()를 부른다.
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class LovePeaceFadeNotice : MonoBehaviour
{
    public float hold = 2f;   // 그대로 보이는 시간(초)
    public float fade = 1f;   // 서서히 사라지는 시간(초)
    CanvasGroup group;
    float left;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0;
        group.blocksRaycasts = false;
    }

    public void Hide() { left = 0; if (group) group.alpha = 0; }

    public void Show() { left = hold + fade; group.alpha = 1; }

    void Update()
    {
        if (left <= 0) return;
        left -= Time.deltaTime;
        group.alpha = Mathf.Clamp01(left / fade);
    }
}
