using Cinemachine;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Gamekit3D
{
    // Script ini mengatur perpindahan antar scene atau antar area dalam scene
    // Membutuhkan Collider di GameObject yang sama
    [RequireComponent(typeof(Collider))]
    public class TransitionPoint : MonoBehaviour
    {
        // ============================================================
        // ENUM - pilihan tipe transisi dan kapan transisi terjadi
        // ============================================================

        // Tipe perpindahan:
        // DifferentZone → pindah ke scene level lain (Level1 → Level2)
        // DifferentNonGameplayScene → pindah ke scene non-gameplay (misal menu)
        // SameScene → teleport dalam scene yang sama
        public enum TransitionType
        {
            DifferentZone, DifferentNonGameplayScene, SameScene,
        }

        // Kapan transisi dipicu:
        // ExternalCall → dipanggil manual dari script/event lain
        // OnTriggerEnter → otomatis saat Ellen masuk area collider
        public enum TransitionWhen
        {
            ExternalCall, OnTriggerEnter,
        }

        // ============================================================
        // VARIABEL PUBLIK - diatur dari Inspector
        // ============================================================

        [Tooltip("GameObject yang akan berpindah, contoh: Ellen")]
        public GameObject transitioningGameObject; // Object yang akan berpindah (Ellen)

        [Tooltip("Tipe perpindahan: antar zone, non-gameplay scene, atau dalam scene yang sama")]
        public TransitionType transitionType; // Pilih tipe transisi

        [SceneName]
        public string newSceneName; // Nama scene tujuan (misal: Level2, Level3, Start)

        [Tooltip("Tag SceneTransitionDestination di scene tujuan")]
        public SceneTransitionDestination.DestinationTag transitionDestinationTag; // Tag titik tujuan di scene baru

        [Tooltip("Titik tujuan teleport dalam scene yang sama")]
        public TransitionPoint destinationTransform; // Dipakai kalau tipe SameScene

        [Tooltip("Apa yang memicu transisi: masuk trigger atau dipanggil manual")]
        public TransitionWhen transitionWhen; // Pilih kapan transisi dipicu

        [Tooltip("Apakah transisi butuh item tertentu di inventori?")]
        public bool requiresInventoryCheck; // Cek inventori sebelum transisi

        [Tooltip("Inventori yang akan dicek")]
        public Gamekit3D.InventoryController inventoryController;

        [Tooltip("Item yang dibutuhkan")]
        public Gamekit3D.InventoryController.InventoryChecker inventoryCheck;

        // ============================================================
        // VARIABEL PRIVATE
        // ============================================================

        bool m_TransitioningGameObjectPresent; // Apakah Ellen sudah ada di area trigger

        // ============================================================
        // [DIPAKAI] Dipanggil Unity saat scene pertama dimuat
        // Kalau mode ExternalCall, langsung tandai Ellen sudah siap
        // ============================================================
        void Start()
        {
            if (transitionWhen == TransitionWhen.ExternalCall)
                m_TransitioningGameObjectPresent = true;
        }

        // ============================================================
        // [DIPAKAI] Dipanggil Unity saat object lain masuk area collider
        // Kalau yang masuk adalah Ellen dan mode OnTriggerEnter → langsung pindah
        // ============================================================
        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject == transitioningGameObject)
            {
                m_TransitioningGameObjectPresent = true;

                // Jangan transisi kalau layar sedang fade atau sudah dalam proses transisi
                if (ScreenFader.IsFading || SceneController.Transitioning)
                    return;

                // Kalau mode OnTriggerEnter → langsung jalankan transisi
                if (transitionWhen == TransitionWhen.OnTriggerEnter)
                    TransitionInternal();
            }
        }

        // ============================================================
        // Dipanggil Unity saat Ellen keluar dari area collider
        // ============================================================
        void OnTriggerExit(Collider other)
        {
            if (other.gameObject == transitioningGameObject)
                m_TransitioningGameObjectPresent = false;
        }

        // ============================================================
        // [DIPAKAI] Fungsi internal yang menjalankan proses transisi
        // Dipanggil oleh OnTriggerEnter atau Transition()
        // ============================================================
        protected void TransitionInternal()
        {
            // Kalau butuh cek inventori, pastikan item tersedia dulu
            if (requiresInventoryCheck)
            {
                if (!inventoryCheck.CheckInventory(inventoryController))
                    return; // Batalkan kalau item tidak ada
            }

            if (transitionType == TransitionType.SameScene)
            {
                // Teleport dalam scene yang sama
                GameObjectTeleporter.Teleport(transitioningGameObject, destinationTransform.transform);
            }
            else
            {
                // Pindah ke scene lain (Level2, Level3, Start, dll)
                SceneController.TransitionToScene(this);
            }
        }

        // ============================================================
        // [DIPAKAI] Fungsi publik untuk memicu transisi dari luar script
        // Dipakai saat mode ExternalCall
        // Contoh: dipanggil dari On Death event musuh
        // ============================================================
        public void Transition()
        {
            if (m_TransitioningGameObjectPresent)
                if (transitionWhen == TransitionWhen.ExternalCall)
                    TransitionInternal();
        }

        // ============================================================
        // Dipanggil setiap frame
        // Memungkinkan transisi menggunakan tombol joystick (controller)
        // ============================================================
        public void Update()
        {
            if (Input.GetKeyDown(KeyCode.Joystick1Button0))
            {
                Transition();
            }
        }
    }
}
