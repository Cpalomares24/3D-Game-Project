using UnityEngine;
using UnityEngine.UI;

// The imported models are static. Move the string and held arrow together.
public class BowView : MonoBehaviour
{
    [SerializeField] private Transform bow;
    [SerializeField] private Transform heldArrow;
    [SerializeField] private LineRenderer bowstring;
    [SerializeField] private Image chargeFill;
    [SerializeField] private GameObject hitMarker;
    [SerializeField] private float drawDistance = 0.095f;

    private Vector3 restPosition;
    private Vector3 arrowRest;

    public Vector3 ArrowStart => bow.position;

    private void Awake()
    {
        restPosition = bow.localPosition;
        arrowRest = heldArrow.localPosition;
    }

    public void ShowDraw(bool drawing, float charge, bool ready)
    {
        bow.localPosition = restPosition + new Vector3(0.055f, 0.06f, 0f) * charge;
        heldArrow.localPosition = arrowRest - Vector3.forward * (drawDistance * charge);
        heldArrow.gameObject.SetActive(ready);
        bowstring.SetPosition(1, heldArrow.localPosition);

        chargeFill.transform.parent.gameObject.SetActive(drawing);
        chargeFill.fillAmount = charge;
    }

    public void ShowHit()
    {
        if (!isActiveAndEnabled)
            return;

        hitMarker.SetActive(true);
        CancelInvoke(nameof(HideHit));
        Invoke(nameof(HideHit), 0.15f);
    }

    private void HideHit()
    {
        hitMarker.SetActive(false);
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(HideHit));
        HideHit();
    }
}
