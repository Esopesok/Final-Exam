using System;
using UnityEngine;

/// <summary>
/// Hollow Knight tarzi cok katmanli parallax arka plan.
/// Her katman kameranin hareketini farkli oranda takip eder:
///   parallaxFactor = 1   -> kamerayla birlikte hareket eder (cok uzak: gokyuzu)
///   parallaxFactor = 0.5 -> yarim hizda (orta mesafe: daglar, agaclar)
///   parallaxFactor = 0   -> dunyaya sabit (oyun katmani)
///   parallaxFactor < 0   -> kameraya ters/hizli kayar (oyuncunun ONUNDEKI on plan objeleri)
/// "Infinite Horizontal" acik katmanlar yatayda sonsuz tekrar eder (SpriteRenderer otomatik Tiled yapilir).
/// "Auto Scroll Speed" ile kamera dursa bile hareket eden katmanlar (bulut, sis) yapilabilir.
/// </summary>
[DefaultExecutionOrder(100)] // CameraFollow2D'den sonra calissin
public class ParallaxBackground : MonoBehaviour
{
    [Serializable]
    public class Layer
    {
        public Transform transform;
        [Tooltip("X/Y icin kamera takip orani. 1=kamerayla gider, 0=sabit, negatif=on plan.")]
        public Vector2 parallaxFactor = new Vector2(0.5f, 0.5f);
        [Tooltip("Yatayda sonsuz tekrar (SpriteRenderer gerektirir).")]
        public bool infiniteHorizontal = true;
        [Tooltip("Kamera dursa bile surekli kayma hizi (birim/sn). Bulutlar icin or. -0.3")]
        public float autoScrollSpeed = 0f;

        [NonSerialized] public Vector3 startPosition;
        [NonSerialized] public float tileWidth;
        [NonSerialized] public float autoOffset;
    }

    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Layer[] layers = Array.Empty<Layer>();

    private Vector3 cameraStartPosition;

    private void Start()
    {
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (cameraTransform == null) { Debug.LogWarning("ParallaxBackground: Kamera bulunamadi.", this); enabled = false; return; }

        cameraStartPosition = cameraTransform.position;

        foreach (var layer in layers)
        {
            if (layer.transform == null) continue;
            layer.startPosition = layer.transform.position;

            if (layer.infiniteHorizontal)
            {
                var sr = layer.transform.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    // Tek parcanin dunya genisligi
                    float spriteWidth = sr.sprite.bounds.size.x;
                    layer.tileWidth = spriteWidth * Mathf.Abs(layer.transform.lossyScale.x);

                    // Sprite'i 3 kat genislikte doseyerek kameranin iki yanini da kapat
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.tileMode = SpriteTileMode.Continuous;
                    sr.size = new Vector2(spriteWidth * 3f, sr.sprite.bounds.size.y);
                }
                else
                {
                    Debug.LogWarning($"ParallaxBackground: '{layer.transform.name}' sonsuz tekrar icin SpriteRenderer istiyor.", layer.transform);
                    layer.infiniteHorizontal = false;
                }
            }
        }
    }

    private void LateUpdate()
    {
        Vector3 camPos = cameraTransform.position;
        Vector3 camDelta = camPos - cameraStartPosition;

        foreach (var layer in layers)
        {
            if (layer.transform == null) continue;

            layer.autoOffset += layer.autoScrollSpeed * Time.deltaTime;
            if (layer.infiniteHorizontal && layer.tileWidth > 0f)
                layer.autoOffset = Mathf.Repeat(layer.autoOffset, layer.tileWidth);

            float x = layer.startPosition.x + camDelta.x * layer.parallaxFactor.x + layer.autoOffset;
            float y = layer.startPosition.y + camDelta.y * layer.parallaxFactor.y;

            if (layer.infiniteHorizontal && layer.tileWidth > 0f)
            {
                // Katmani kameraya en yakin "tile" konumuna kaydir -> kesintisiz sonsuz tekrar
                float shift = Mathf.Round((camPos.x - x) / layer.tileWidth) * layer.tileWidth;
                x += shift;
            }

            layer.transform.position = new Vector3(x, y, layer.startPosition.z);
        }
    }
}
