using UnityEngine;
using Gamekit3D.Message;
using System.Collections;

namespace Gamekit3D
{
    // Script ini mengatur semua gerakan dan aksi Ellen (player)
    // Membutuhkan CharacterController dan Animator di GameObject yang sama
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Animator))]
    public class PlayerController : MonoBehaviour, IMessageReceiver
    {
        // ============================================================
        // VARIABEL PUBLIK - bisa diatur dari Inspector di Unity
        // ============================================================

        public float maxForwardSpeed = 8f;   // Kecepatan lari maksimal Ellen
        public float gravity = 20f;           // Seberapa cepat Ellen jatuh saat di udara
        public float jumpSpeed = 10f;         // Kecepatan Ellen saat melompat
        public float minTurnSpeed = 400f;     // Kecepatan putar saat berlari cepat
        public float maxTurnSpeed = 1200f;    // Kecepatan putar saat diam
        public float idleTimeout = 5f;        // Waktu diam sebelum animasi idle random muncul
        public bool canAttack;                // Apakah Ellen boleh menyerang (diaktifkan setelah ambil Staff)

        public CameraSettings cameraSettings; // Referensi kamera untuk menentukan arah gerak
        public MeleeWeapon meleeWeapon;       // Referensi ke weapon (Staff) Ellen

        // Audio player untuk berbagai situasi
        public RandomAudioPlayer footstepPlayer;     // Suara langkah kaki
        public RandomAudioPlayer hurtAudioPlayer;    // Suara saat kena damage
        public RandomAudioPlayer landingPlayer;      // Suara saat mendarat
        public RandomAudioPlayer emoteLandingPlayer; // Suara ekspresi mendarat
        public RandomAudioPlayer emoteDeathPlayer;   // Suara ekspresi mati
        public RandomAudioPlayer emoteAttackPlayer;  // Suara ekspresi menyerang
        public RandomAudioPlayer emoteJumpPlayer;    // Suara ekspresi melompat

        // ============================================================
        // VARIABEL PRIVATE - dipakai internal script ini saja
        // ============================================================

        // Menyimpan state animator saat ini dan sebelumnya
        protected AnimatorStateInfo m_CurrentStateInfo;
        protected AnimatorStateInfo m_NextStateInfo;
        protected bool m_IsAnimatorTransitioning;
        protected AnimatorStateInfo m_PreviousCurrentStateInfo;
        protected AnimatorStateInfo m_PreviousNextStateInfo;
        protected bool m_PreviousIsAnimatorTransitioning;

        protected bool m_IsGrounded = true;       // Apakah Ellen sedang di tanah
        protected bool m_PreviouslyGrounded = true; // Apakah Ellen di tanah frame sebelumnya
        protected bool m_ReadyToJump;             // Apakah Ellen siap melompat

        protected float m_DesiredForwardSpeed;    // Kecepatan yang diinginkan berdasarkan input
        protected float m_ForwardSpeed;           // Kecepatan maju Ellen saat ini
        protected float m_VerticalSpeed;          // Kecepatan vertikal Ellen (naik/turun)

        protected PlayerInput m_Input;            // Referensi ke script input player
        protected CharacterController m_CharCtrl; // Referensi ke CharacterController untuk gerak fisik
        protected Animator m_Animator;            // Referensi ke Animator untuk kontrol animasi

        protected Material m_CurrentWalkingSurface; // Material permukaan yang sedang diinjak
        protected Quaternion m_TargetRotation;      // Rotasi yang dituju Ellen
        protected float m_AngleDiff;                // Selisih sudut antara rotasi sekarang dan tujuan

        protected Collider[] m_OverlapResult = new Collider[8]; // Cache collider musuh terdekat saat attack
        protected bool m_InAttack;  // Apakah Ellen sedang dalam animasi serangan
        protected bool m_InCombo;   // Apakah Ellen sedang dalam combo serangan

        protected Damageable m_Damageable;    // Referensi ke komponen Damageable Ellen
        protected Renderer[] m_Renderers;     // Referensi ke semua Renderer Ellen
        protected Checkpoint m_CurrentCheckpoint; // Checkpoint terakhir yang diinjak Ellen
        protected bool m_Respawning;          // Apakah Ellen sedang dalam proses respawn
        protected float m_IdleTimer;          // Timer untuk menghitung waktu diam

        // ============================================================
        // KONSTANTA - nilai tetap yang tidak boleh diubah sembarangan
        // ============================================================
        const float k_AirborneTurnSpeedProportion = 5.4f; // Proporsi kecepatan putar saat di udara
        const float k_GroundedRayDistance = 1f;            // Jarak raycast ke tanah
        const float k_JumpAbortSpeed = 10f;                // Kecepatan pengurangan lompat saat tombol dilepas
        const float k_MinEnemyDotCoeff = 0.2f;             // Minimum dot product untuk auto-face musuh
        const float k_InverseOneEighty = 1f / 180f;        // Konstanta konversi sudut
        const float k_StickingGravityProportion = 0.3f;    // Gravitasi ringan agar Ellen "nempel" ke tanah
        const float k_GroundAcceleration = 20f;            // Percepatan saat berlari
        const float k_GroundDeceleration = 25f;            // Perlambatan saat berhenti

        // ============================================================
        // HASH ANIMATOR - ID parameter animator (lebih cepat dari string)
        // ============================================================
        readonly int m_HashAirborneVerticalSpeed = Animator.StringToHash("AirborneVerticalSpeed");
        readonly int m_HashForwardSpeed = Animator.StringToHash("ForwardSpeed");
        readonly int m_HashAngleDeltaRad = Animator.StringToHash("AngleDeltaRad");
        readonly int m_HashTimeoutToIdle = Animator.StringToHash("TimeoutToIdle");
        readonly int m_HashGrounded = Animator.StringToHash("Grounded");
        readonly int m_HashInputDetected = Animator.StringToHash("InputDetected");
        readonly int m_HashMeleeAttack = Animator.StringToHash("MeleeAttack");
        readonly int m_HashHurt = Animator.StringToHash("Hurt");
        readonly int m_HashDeath = Animator.StringToHash("Death");
        readonly int m_HashRespawn = Animator.StringToHash("Respawn");
        readonly int m_HashHurtFromX = Animator.StringToHash("HurtFromX");
        readonly int m_HashHurtFromY = Animator.StringToHash("HurtFromY");
        readonly int m_HashStateTime = Animator.StringToHash("StateTime");
        readonly int m_HashFootFall = Animator.StringToHash("FootFall");

        // Hash untuk state animator
        readonly int m_HashLocomotion = Animator.StringToHash("Locomotion");
        readonly int m_HashAirborne = Animator.StringToHash("Airborne");
        readonly int m_HashLanding = Animator.StringToHash("Landing");
        readonly int m_HashEllenCombo1 = Animator.StringToHash("EllenCombo1");
        readonly int m_HashEllenCombo2 = Animator.StringToHash("EllenCombo2");
        readonly int m_HashEllenCombo3 = Animator.StringToHash("EllenCombo3");
        readonly int m_HashEllenCombo4 = Animator.StringToHash("EllenCombo4");
        readonly int m_HashEllenDeath = Animator.StringToHash("EllenDeath");

        readonly int m_HashBlockInput = Animator.StringToHash("BlockInput");

        // Cek apakah ada input gerakan dari player
        protected bool IsMoveInput
        {
            get { return !Mathf.Approximately(m_Input.MoveInput.sqrMagnitude, 0f); }
        }

        // ============================================================
        // [DIPAKAI] Dipanggil dari StaffTakeTrigger saat Ellen ambil Staff
        // Mengaktifkan kemampuan menyerang Ellen
        // ============================================================
        public void SetCanAttack(bool canAttack)
        {
            this.canAttack = canAttack;
        }

        // ============================================================
        // [DIPAKAI] Dipanggil Unity saat script pertama kali aktif di scene
        // Mengambil referensi komponen yang dibutuhkan
        // ============================================================
        void Awake()
        {
            m_Input = GetComponent<PlayerInput>();        // Ambil referensi PlayerInput
            m_Animator = GetComponent<Animator>();        // Ambil referensi Animator
            m_CharCtrl = GetComponent<CharacterController>(); // Ambil referensi CharacterController

            meleeWeapon.SetOwner(gameObject); // Daftarkan Ellen sebagai pemilik weapon
        }

        // ============================================================
        // [DIPAKAI] Dipanggil Unity setiap kali script diaktifkan
        // Setup awal: damageable, renderer, weapon
        // ============================================================
        void OnEnable()
        {
            SceneLinkedSMB<PlayerController>.Initialise(m_Animator, this);

            m_Damageable = GetComponent<Damageable>();
            m_Damageable.onDamageMessageReceivers.Add(this); // Daftarkan untuk menerima pesan damage

            m_Damageable.isInvulnerable = true; // Ellen kebal saat pertama spawn

            EquipMeleeWeapon(false); // Sembunyikan weapon dulu saat awal

            m_Renderers = GetComponentsInChildren<Renderer>(); // Ambil semua Renderer Ellen
        }

        // ============================================================
        // [DIPAKAI] Dipanggil Unity setiap kali script dinonaktifkan
        // ============================================================
        void OnDisable()
        {
            m_Damageable.onDamageMessageReceivers.Remove(this);

            // Pastikan semua Renderer Ellen terlihat saat script dinonaktifkan
            for (int i = 0; i < m_Renderers.Length; ++i)
            {
                m_Renderers[i].enabled = true;
            }
        }

        // ============================================================
        // [DIPAKAI - INTI UTAMA] Dipanggil setiap Physics step (FixedUpdate)
        // Ini adalah fungsi utama yang mengatur semua aksi Ellen setiap frame:
        // gerak, lompat, attack, rotasi, audio, idle
        // ============================================================
        void FixedUpdate()
        {
            CacheAnimatorState();    // Simpan state animator
            UpdateInputBlocking();   // Cek apakah input harus diblokir

            EquipMeleeWeapon(IsWeaponEquiped()); // Aktif/nonaktifkan weapon sesuai animasi

            m_Animator.SetFloat(m_HashStateTime, Mathf.Repeat(m_Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f));
            m_Animator.ResetTrigger(m_HashMeleeAttack);

            // [DIPAKAI] Jika tombol attack ditekan DAN Ellen boleh menyerang → trigger animasi attack
            if (m_Input.Attack && canAttack)
                m_Animator.SetTrigger(m_HashMeleeAttack);

            CalculateForwardMovement(); // Hitung gerakan maju
            CalculateVerticalMovement(); // Hitung gerakan vertikal (lompat/jatuh)

            SetTargetRotation(); // Tentukan arah hadap Ellen

            if (IsOrientationUpdated() && IsMoveInput)
                UpdateOrientation(); // Putar Ellen ke arah yang dituju

            PlayAudio();    // Mainkan suara sesuai aksi
            TimeoutToIdle(); // Hitung waktu diam untuk idle random

            m_PreviouslyGrounded = m_IsGrounded;
        }

        // Simpan state animator frame ini untuk dibandingkan frame berikutnya
        void CacheAnimatorState()
        {
            m_PreviousCurrentStateInfo = m_CurrentStateInfo;
            m_PreviousNextStateInfo = m_NextStateInfo;
            m_PreviousIsAnimatorTransitioning = m_IsAnimatorTransitioning;

            m_CurrentStateInfo = m_Animator.GetCurrentAnimatorStateInfo(0);
            m_NextStateInfo = m_Animator.GetNextAnimatorStateInfo(0);
            m_IsAnimatorTransitioning = m_Animator.IsInTransition(0);
        }

        // Blokir input saat animasi tertentu berjalan (misal animasi mati)
        void UpdateInputBlocking()
        {
            bool inputBlocked = m_CurrentStateInfo.tagHash == m_HashBlockInput && !m_IsAnimatorTransitioning;
            inputBlocked |= m_NextStateInfo.tagHash == m_HashBlockInput;
            m_Input.playerControllerInputBlocked = inputBlocked;
        }

        // Cek apakah Ellen sedang dalam animasi combo (weapon harus aktif)
        bool IsWeaponEquiped()
        {
            bool equipped = m_NextStateInfo.shortNameHash == m_HashEllenCombo1 || m_CurrentStateInfo.shortNameHash == m_HashEllenCombo1;
            equipped |= m_NextStateInfo.shortNameHash == m_HashEllenCombo2 || m_CurrentStateInfo.shortNameHash == m_HashEllenCombo2;
            equipped |= m_NextStateInfo.shortNameHash == m_HashEllenCombo3 || m_CurrentStateInfo.shortNameHash == m_HashEllenCombo3;
            equipped |= m_NextStateInfo.shortNameHash == m_HashEllenCombo4 || m_CurrentStateInfo.shortNameHash == m_HashEllenCombo4;

            return equipped;
        }

        // Aktifkan atau nonaktifkan weapon Ellen
        void EquipMeleeWeapon(bool equip)
        {
            meleeWeapon.gameObject.SetActive(equip);
            m_InAttack = false;
            m_InCombo = equip;

            if (!equip)
                m_Animator.ResetTrigger(m_HashMeleeAttack);
        }

        // ============================================================
        // [DIPAKAI] Hitung kecepatan gerak maju Ellen berdasarkan input WASD
        // ============================================================
        void CalculateForwardMovement()
        {
            Vector2 moveInput = m_Input.MoveInput;
            if (moveInput.sqrMagnitude > 1f)
                moveInput.Normalize(); // Normalisasi agar diagonal tidak lebih cepat

            m_DesiredForwardSpeed = moveInput.magnitude * maxForwardSpeed;

            // Percepat saat ada input, perlambat saat tidak ada input
            float acceleration = IsMoveInput ? k_GroundAcceleration : k_GroundDeceleration;

            // Gerakkan kecepatan menuju target secara smooth
            m_ForwardSpeed = Mathf.MoveTowards(m_ForwardSpeed, m_DesiredForwardSpeed, acceleration * Time.deltaTime);

            // Kirim kecepatan ke Animator untuk memilih animasi yang tepat
            m_Animator.SetFloat(m_HashForwardSpeed, m_ForwardSpeed);
        }

        // ============================================================
        // [DIPAKAI] Hitung gerakan vertikal Ellen (lompat dan gravitasi)
        // ============================================================
        void CalculateVerticalMovement()
        {
            // Siap lompat kalau tombol jump dilepas dan Ellen di tanah
            if (!m_Input.JumpInput && m_IsGrounded)
                m_ReadyToJump = true;

            if (m_IsGrounded)
            {
                // Gravitasi kecil agar Ellen "nempel" ke tanah
                m_VerticalSpeed = -gravity * k_StickingGravityProportion;

                // Jika tombol jump ditekan, siap lompat, dan tidak sedang combo
                if (m_Input.JumpInput && m_ReadyToJump && !m_InCombo)
                {
                    m_VerticalSpeed = jumpSpeed; // Set kecepatan lompat
                    m_IsGrounded = false;
                    m_ReadyToJump = false;
                }
            }
            else
            {
                // Kurangi kecepatan lompat saat tombol jump dilepas (lompat pendek vs panjang)
                if (!m_Input.JumpInput && m_VerticalSpeed > 0.0f)
                    m_VerticalSpeed -= k_JumpAbortSpeed * Time.deltaTime;

                if (Mathf.Approximately(m_VerticalSpeed, 0f))
                    m_VerticalSpeed = 0f;

                // Terapkan gravitasi saat di udara
                m_VerticalSpeed -= gravity * Time.deltaTime;
            }
        }

        // ============================================================
        // [DIPAKAI] Tentukan arah hadap Ellen berdasarkan input dan posisi musuh
        // Saat menyerang, Ellen otomatis menghadap musuh terdekat
        // ============================================================
        void SetTargetRotation()
        {
            Vector2 moveInput = m_Input.MoveInput;
            Vector3 localMovementDirection = new Vector3(moveInput.x, 0f, moveInput.y).normalized;

            Vector3 forward = Quaternion.Euler(0f, cameraSettings.Current.m_XAxis.Value, 0f) * Vector3.forward;
            forward.y = 0f;
            forward.Normalize();

            Quaternion targetRotation;

            if (Mathf.Approximately(Vector3.Dot(localMovementDirection, Vector3.forward), -1.0f))
                targetRotation = Quaternion.LookRotation(-forward);
            else
            {
                Quaternion cameraToInputOffset = Quaternion.FromToRotation(Vector3.forward, localMovementDirection);
                targetRotation = Quaternion.LookRotation(cameraToInputOffset * forward);
            }

            Vector3 resultingForward = targetRotation * Vector3.forward;

            // Saat menyerang, cari musuh terdekat dan hadap ke sana
            if (m_InAttack)
            {
                Vector3 centre = transform.position + transform.forward * 2.0f + transform.up;
                Vector3 halfExtents = new Vector3(3.0f, 1.0f, 2.0f);
                int layerMask = 1 << LayerMask.NameToLayer("Enemy");
                int count = Physics.OverlapBoxNonAlloc(centre, halfExtents, m_OverlapResult, targetRotation, layerMask);

                float closestDot = 0.0f;
                Vector3 closestForward = Vector3.zero;
                int closest = -1;

                for (int i = 0; i < count; ++i)
                {
                    Vector3 playerToEnemy = m_OverlapResult[i].transform.position - transform.position;
                    playerToEnemy.y = 0;
                    playerToEnemy.Normalize();

                    float d = Vector3.Dot(resultingForward, playerToEnemy);

                    if (d > k_MinEnemyDotCoeff && d > closestDot)
                    {
                        closestForward = playerToEnemy;
                        closestDot = d;
                        closest = i;
                    }
                }

                if (closest != -1)
                {
                    resultingForward = closestForward;
                    transform.rotation = Quaternion.LookRotation(resultingForward);
                }
            }

            float angleCurrent = Mathf.Atan2(transform.forward.x, transform.forward.z) * Mathf.Rad2Deg;
            float targetAngle = Mathf.Atan2(resultingForward.x, resultingForward.z) * Mathf.Rad2Deg;

            m_AngleDiff = Mathf.DeltaAngle(angleCurrent, targetAngle);
            m_TargetRotation = targetRotation;
        }

        // Cek apakah rotasi Ellen perlu diupdate frame ini
        bool IsOrientationUpdated()
        {
            bool updateOrientationForLocomotion = !m_IsAnimatorTransitioning && m_CurrentStateInfo.shortNameHash == m_HashLocomotion || m_NextStateInfo.shortNameHash == m_HashLocomotion;
            bool updateOrientationForAirborne = !m_IsAnimatorTransitioning && m_CurrentStateInfo.shortNameHash == m_HashAirborne || m_NextStateInfo.shortNameHash == m_HashAirborne;
            bool updateOrientationForLanding = !m_IsAnimatorTransitioning && m_CurrentStateInfo.shortNameHash == m_HashLanding || m_NextStateInfo.shortNameHash == m_HashLanding;

            return updateOrientationForLocomotion || updateOrientationForAirborne || updateOrientationForLanding || m_InCombo && !m_InAttack;
        }

        // Putar Ellen secara smooth ke arah yang dituju
        void UpdateOrientation()
        {
            m_Animator.SetFloat(m_HashAngleDeltaRad, m_AngleDiff * Mathf.Deg2Rad);

            Vector3 localInput = new Vector3(m_Input.MoveInput.x, 0f, m_Input.MoveInput.y);
            float groundedTurnSpeed = Mathf.Lerp(maxTurnSpeed, minTurnSpeed, m_ForwardSpeed / m_DesiredForwardSpeed);
            float actualTurnSpeed = m_IsGrounded ? groundedTurnSpeed : Vector3.Angle(transform.forward, localInput) * k_InverseOneEighty * k_AirborneTurnSpeedProportion * groundedTurnSpeed;
            m_TargetRotation = Quaternion.RotateTowards(transform.rotation, m_TargetRotation, actualTurnSpeed * Time.deltaTime);

            transform.rotation = m_TargetRotation;
        }

        // ============================================================
        // [DIPAKAI] Mainkan suara sesuai aksi Ellen
        // Langkah, mendarat, lompat, kena pukul, mati, menyerang
        // ============================================================
        void PlayAudio()
        {
            float footfallCurve = m_Animator.GetFloat(m_HashFootFall);

            // Suara langkah kaki
            if (footfallCurve > 0.01f && !footstepPlayer.playing && footstepPlayer.canPlay)
            {
                footstepPlayer.playing = true;
                footstepPlayer.canPlay = false;
                footstepPlayer.PlayRandomClip(m_CurrentWalkingSurface, m_ForwardSpeed < 4 ? 0 : 1);
            }
            else if (footstepPlayer.playing)
                footstepPlayer.playing = false;
            else if (footfallCurve < 0.01f && !footstepPlayer.canPlay)
                footstepPlayer.canPlay = true;

            // Suara mendarat
            if (m_IsGrounded && !m_PreviouslyGrounded)
            {
                landingPlayer.PlayRandomClip(m_CurrentWalkingSurface, bankId: m_ForwardSpeed < 4 ? 0 : 1);
                emoteLandingPlayer.PlayRandomClip();
            }

            // Suara lompat
            if (!m_IsGrounded && m_PreviouslyGrounded && m_VerticalSpeed > 0f)
                emoteJumpPlayer.PlayRandomClip();

            // Suara kena damage
            if (m_CurrentStateInfo.shortNameHash == m_HashHurt && m_PreviousCurrentStateInfo.shortNameHash != m_HashHurt)
                hurtAudioPlayer.PlayRandomClip();

            // Suara mati
            if (m_CurrentStateInfo.shortNameHash == m_HashEllenDeath && m_PreviousCurrentStateInfo.shortNameHash != m_HashEllenDeath)
                emoteDeathPlayer.PlayRandomClip();

            // Suara menyerang (combo)
            if (m_CurrentStateInfo.shortNameHash == m_HashEllenCombo1 && m_PreviousCurrentStateInfo.shortNameHash != m_HashEllenCombo1 ||
                m_CurrentStateInfo.shortNameHash == m_HashEllenCombo2 && m_PreviousCurrentStateInfo.shortNameHash != m_HashEllenCombo2 ||
                m_CurrentStateInfo.shortNameHash == m_HashEllenCombo3 && m_PreviousCurrentStateInfo.shortNameHash != m_HashEllenCombo3 ||
                m_CurrentStateInfo.shortNameHash == m_HashEllenCombo4 && m_PreviousCurrentStateInfo.shortNameHash != m_HashEllenCombo4)
                emoteAttackPlayer.PlayRandomClip();
        }

        // Hitung waktu diam dan trigger animasi idle random setelah 5 detik
        void TimeoutToIdle()
        {
            bool inputDetected = IsMoveInput || m_Input.Attack || m_Input.JumpInput;
            if (m_IsGrounded && !inputDetected)
            {
                m_IdleTimer += Time.deltaTime;
                if (m_IdleTimer >= idleTimeout)
                {
                    m_IdleTimer = 0f;
                    m_Animator.SetTrigger(m_HashTimeoutToIdle);
                }
            }
            else
            {
                m_IdleTimer = 0f;
                m_Animator.ResetTrigger(m_HashTimeoutToIdle);
            }

            m_Animator.SetBool(m_HashInputDetected, inputDetected);
        }

        // ============================================================
        // [DIPAKAI - PENTING] Dipanggil setelah FixedUpdate oleh Animator
        // Ini yang benar-benar MENGGERAKKAN Ellen menggunakan CharacterController
        // Menggabungkan animasi root motion + gravitasi + kecepatan maju
        // ============================================================
        void OnAnimatorMove()
        {
            Vector3 movement;

            if (m_IsGrounded)
            {
                // Raycast ke bawah untuk deteksi tanah
                RaycastHit hit;
                Ray ray = new Ray(transform.position + Vector3.up * k_GroundedRayDistance * 0.5f, -Vector3.up);
                if (Physics.Raycast(ray, out hit, k_GroundedRayDistance, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    // Gerakan mengikuti kemiringan tanah
                    movement = Vector3.ProjectOnPlane(m_Animator.deltaPosition, hit.normal);

                    // Simpan material tanah untuk audio langkah
                    Renderer groundRenderer = hit.collider.GetComponentInChildren<Renderer>();
                    m_CurrentWalkingSurface = groundRenderer ? groundRenderer.sharedMaterial : null;
                }
                else
                {
                    movement = m_Animator.deltaPosition;
                    m_CurrentWalkingSurface = null;
                }
            }
            else
            {
                // Saat di udara, gerak hanya ke depan
                movement = m_ForwardSpeed * transform.forward * Time.deltaTime;
            }

            // Putar karakter sesuai animasi
            m_CharCtrl.transform.rotation *= m_Animator.deltaRotation;

            // Tambahkan kecepatan vertikal (gravitasi/lompat)
            movement += m_VerticalSpeed * Vector3.up * Time.deltaTime;

            // GERAKKAN Ellen!
            m_CharCtrl.Move(movement);

            // Update status apakah Ellen di tanah
            m_IsGrounded = m_CharCtrl.isGrounded;

            if (!m_IsGrounded)
                m_Animator.SetFloat(m_HashAirborneVerticalSpeed, m_VerticalSpeed);

            m_Animator.SetBool(m_HashGrounded, m_IsGrounded);
        }

        // ============================================================
        // [DIPAKAI] Dipanggil oleh Animation Event saat Ellen mulai ayun Staff
        // ============================================================
        public void MeleeAttackStart(int throwing = 0)
        {
            meleeWeapon.BeginAttack(throwing != 0);
            m_InAttack = true;
        }

        // ============================================================
        // [DIPAKAI] Dipanggil oleh Animation Event saat Ellen selesai ayun Staff
        // ============================================================
        public void MeleeAttackEnd()
        {
            meleeWeapon.EndAttack();
            m_InAttack = false;
        }

        // ============================================================
        // [DIPAKAI] Dipanggil oleh Checkpoint saat Ellen menginjak checkpoint
        // ============================================================
        public void SetCheckpoint(Checkpoint checkpoint)
        {
            if (checkpoint != null)
                m_CurrentCheckpoint = checkpoint;
        }

        // ============================================================
        // [DIPAKAI] Proses respawn Ellen setelah mati
        // Menunggu animasi mati → fade out → pindah ke checkpoint → fade in
        // ============================================================
        public void Respawn()
        {
            StartCoroutine(RespawnRoutine());
        }

        protected IEnumerator RespawnRoutine()
        {
            // Tunggu animasi mati selesai
            while (m_CurrentStateInfo.shortNameHash != m_HashEllenDeath || !m_IsAnimatorTransitioning)
                yield return null;

            // Fade out layar
            yield return StartCoroutine(ScreenFader.FadeSceneOut());
            while (ScreenFader.IsFading)
                yield return null;

            // Aktifkan efek spawn
            EllenSpawn spawn = GetComponentInChildren<EllenSpawn>();
            spawn.enabled = true;

            // Pindahkan Ellen ke posisi checkpoint terakhir
            if (m_CurrentCheckpoint != null)
            {
                transform.position = m_CurrentCheckpoint.transform.position;
                transform.rotation = m_CurrentCheckpoint.transform.rotation;
            }

            m_Animator.SetTrigger(m_HashRespawn);
            spawn.StartEffect();

            // Fade in layar
            yield return StartCoroutine(ScreenFader.FadeSceneIn());

            m_Damageable.ResetDamage();
        }

        // Dipanggil saat respawn selesai, Ellen tidak lagi kebal
        public void RespawnFinished()
        {
            m_Respawning = false;
            m_Damageable.isInvulnerable = false;
        }

        // ============================================================
        // [DIPAKAI] Menerima pesan damage dari sistem Damageable
        // Dipanggil saat Ellen kena serangan musuh
        // ============================================================
        public void OnReceiveMessage(MessageType type, object sender, object data)
        {
            switch (type)
            {
                case MessageType.DAMAGED:
                    {
                        Damageable.DamageMessage damageData = (Damageable.DamageMessage)data;
                        Damaged(damageData); // Ellen kena damage
                    }
                    break;
                case MessageType.DEAD:
                    {
                        Damageable.DamageMessage damageData = (Damageable.DamageMessage)data;
                        Die(damageData); // Ellen mati
                    }
                    break;
            }
        }

        // ============================================================
        // [DIPAKAI] Reaksi Ellen saat kena damage
        // Trigger animasi hurt, kamera getar, dan suara
        // ============================================================
        void Damaged(Damageable.DamageMessage damageMessage)
        {
            m_Animator.SetTrigger(m_HashHurt);

            // Hitung arah datangnya damage untuk animasi hurt yang tepat
            Vector3 forward = damageMessage.damageSource - transform.position;
            forward.y = 0f;
            Vector3 localHurt = transform.InverseTransformDirection(forward);

            m_Animator.SetFloat(m_HashHurtFromX, localHurt.x);
            m_Animator.SetFloat(m_HashHurtFromY, localHurt.z);

            // Getar kamera
            CameraShake.Shake(CameraShake.k_PlayerHitShakeAmount, CameraShake.k_PlayerHitShakeTime);

            if (hurtAudioPlayer != null)
                hurtAudioPlayer.PlayRandomClip();
        }

        // ============================================================
        // [DIPAKAI] Reaksi Ellen saat mati
        // Trigger animasi mati dan mulai proses respawn
        // ============================================================
        public void Die(Damageable.DamageMessage damageMessage)
        {
            m_Animator.SetTrigger(m_HashDeath);
            m_ForwardSpeed = 0f;
            m_VerticalSpeed = 0f;
            m_Respawning = true;
            m_Damageable.isInvulnerable = true;
        }
    }
}
