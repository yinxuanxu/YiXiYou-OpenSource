using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zaomeng
{
    /// <summary>关卡流程与全局状态：金币、击杀、飘字、胜负判定、重开。</summary>
    [DisallowMultipleComponent]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("玩家")]
        public Transform playerTransform;
        public PlayerController3D playerController;
        public Damageable playerHealth;
        public PlayerEquipment playerEquipment;

        [Header("场景")]
        public CameraFollow cameraFollow;
        public EnemyAI boss;
        public Transform spawnPoint;

        [Header("胜利条件")]
        public bool requireBoss = true;

        public int Coins { get; private set; }
        public int Kills { get; private set; }
        public int TotalEnemies { get; private set; }
        public bool IsGameOver { get; private set; }
        public bool IsVictory { get; private set; }

        public Transform PlayerTransform
        {
            get { return playerTransform != null ? playerTransform : (playerController != null ? playerController.transform : null); }
        }

        public event Action StatsChanged;

        public struct Popup
        {
            public Vector3 world;
            public string text;
            public Color color;
            public float born;
            public float duration;
            public float size;
        }

        readonly List<Popup> popups = new List<Popup>();
        public IList<Popup> Popups { get { return popups; } }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            if (playerTransform == null && playerController != null) playerTransform = playerController.transform;
            if (playerHealth == null && playerTransform != null) playerHealth = playerTransform.GetComponent<Damageable>();
            if (playerEquipment == null && playerTransform != null) playerEquipment = playerTransform.GetComponent<PlayerEquipment>();
            if (cameraFollow == null) cameraFollow = FindObjectOfType<CameraFollow>();

            if (playerHealth != null) playerHealth.Died += OnPlayerDied;

            TotalEnemies = FindObjectsOfType<EnemyAI>().Length;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R) && (IsGameOver || IsVictory)) Restart();

            for (int i = popups.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime - popups[i].born > popups[i].duration) popups.RemoveAt(i);
            }
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            RaiseStats();
        }

        public void RegisterKill(EnemyAI enemy)
        {
            Kills++;
            RaiseStats();

            if (requireBoss)
            {
                if (enemy != null && enemy.isBoss) Victory();
            }
            else if (Kills >= TotalEnemies)
            {
                Victory();
            }
        }

        public void PopDamage(Vector3 world, int amount, bool heavy)
        {
            if (amount <= 0) return;
            Popup p = new Popup();
            p.world = world;
            p.text = heavy ? amount + "!" : amount.ToString();
            p.color = heavy ? new Color(1f, 0.72f, 0.2f) : new Color(1f, 0.95f, 0.85f);
            p.born = Time.unscaledTime;
            p.duration = heavy ? 0.85f : 0.65f;
            p.size = heavy ? 30f : 22f;
            popups.Add(p);
        }

        public void PopText(Vector3 world, string text, Color color)
        {
            Popup p = new Popup();
            p.world = world;
            p.text = text;
            p.color = color;
            p.born = Time.unscaledTime;
            p.duration = 1.1f;
            p.size = 20f;
            popups.Add(p);
        }

        void OnPlayerDied(DamageInfo info)
        {
            if (IsVictory) return;
            IsGameOver = true;
            Time.timeScale = 1f;
            if (cameraFollow != null) cameraFollow.Shake(0.35f, 0.4f);
        }

        public void Victory()
        {
            if (IsVictory || IsGameOver) return;
            IsVictory = true;
            Time.timeScale = 1f;
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        void RaiseStats()
        {
            if (StatsChanged != null) StatsChanged();
        }
    }
}
