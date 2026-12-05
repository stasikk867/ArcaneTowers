using System.Collections.Generic;
using UnityEngine;

// Менеджер звуку: фонова музика та звукові ефекти.
// Звуки лежать у Assets/Resources/Audio/<назва>.* і завантажуються за назвою.
// Якщо для події є кілька варіантів (sword_1, sword_2 ...), береться випадковий.
// Об'єкт створюється автоматично при першому зверненні — нічого не треба
// додавати на сцену вручну.
public class GameAudio : MonoBehaviour
{
    public enum Sfx
    {
        Spawn,
        CardPlay,
        Sword,
        Bow,
        ArrowHit,
        TowerShot,
        MagicHit,
        Fireball,
        FireballCast,
        Healing,
        Frost,
        UnitDeath,
        BuildingHit,
        TowerDestroyed,
        Victory,
        Defeat,
        Draw,
        UiClick,
        Denied,
        FinalMinute
    }

    private static readonly Dictionary<Sfx, string> fileNames = new Dictionary<Sfx, string>
    {
        { Sfx.Spawn, "spawn" },
        { Sfx.CardPlay, "card" },
        { Sfx.Sword, "sword" },
        { Sfx.Bow, "bow" },
        { Sfx.ArrowHit, "arrow_hit" },
        { Sfx.TowerShot, "tower_shot" },
        { Sfx.MagicHit, "magic_hit" },
        { Sfx.Fireball, "fireball_explosion" },
        { Sfx.FireballCast, "fireball_cast" },
        { Sfx.Healing, "healing" },
        { Sfx.Frost, "frost" },
        { Sfx.UnitDeath, "unit_death" },
        { Sfx.BuildingHit, "building_hit" },
        { Sfx.TowerDestroyed, "tower_destroyed" },
        { Sfx.Victory, "victory" },
        { Sfx.Defeat, "defeat" },
        { Sfx.Draw, "draw" },
        { Sfx.UiClick, "ui_click" },
        { Sfx.Denied, "denied" },
        { Sfx.FinalMinute, "final_minute" }
    };

    // Гучність окремих подій (часті звуки — тихіше).
    private static readonly Dictionary<Sfx, float> volumes = new Dictionary<Sfx, float>
    {
        { Sfx.Sword, 0.45f },
        { Sfx.Bow, 0.4f },
        { Sfx.ArrowHit, 0.35f },
        { Sfx.TowerShot, 0.4f },
        { Sfx.MagicHit, 0.4f },
        { Sfx.BuildingHit, 0.35f },
        { Sfx.UnitDeath, 0.5f },
        { Sfx.Spawn, 0.6f }
    };

    // Мінімальний інтервал між однаковими звуками, щоб не було "каші".
    private const float MinRepeatInterval = 0.06f;

    public static float MasterVolume = 1f;
    public static float MusicVolume = 0.35f;

    private static GameAudio instance;

    private readonly Dictionary<Sfx, AudioClip[]> clips = new Dictionary<Sfx, AudioClip[]>();
    private readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
    private readonly List<AudioSource> pool = new List<AudioSource>();
    private AudioSource music;
    private bool finalMinute;

    public static GameAudio Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("GameAudio");
                instance = go.AddComponent<GameAudio>();
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    // Автоматичний запуск музики разом зі сценою.
    internal static void Bootstrap()
    {
        Instance.StartMusic();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        LoadClips();

        for (int i = 0; i < 12; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            pool.Add(src);
        }

        music = gameObject.AddComponent<AudioSource>();
        music.loop = true;
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.volume = MusicVolume;
    }

    private void LoadClips()
    {
        AudioClip[] all = Resources.LoadAll<AudioClip>("Audio");

        foreach (var pair in fileNames)
        {
            List<AudioClip> found = new List<AudioClip>();

            foreach (AudioClip clip in all)
            {
                string n = clip.name.ToLowerInvariant();
                if (n == pair.Value || n.StartsWith(pair.Value + "_"))
                    found.Add(clip);
            }

            clips[pair.Key] = found.ToArray();
        }
    }

    public void StartMusic()
    {
        AudioClip clip = Resources.Load<AudioClip>("Audio/music_battle");
        if (clip == null || music == null)
            return;

        music.clip = clip;
        music.pitch = 1f;
        music.volume = MusicVolume;
        music.Play();
    }

    // Динамічна музика: в останню хвилину трохи швидше й гучніше.
    public void SetFinalMinute(bool value)
    {
        if (finalMinute == value || music == null) return;
        finalMinute = value;
        music.pitch = value ? 1.1f : 1f;
        music.volume = value ? MusicVolume * 1.25f : MusicVolume;
    }

    public void StopMusic(float fadeTime = 1f)
    {
        if (music != null && music.isPlaying)
            StartCoroutine(FadeOut(music, fadeTime));
    }

    private System.Collections.IEnumerator FadeOut(AudioSource src, float time)
    {
        float start = src.volume;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            src.volume = Mathf.Lerp(start, 0f, t / time);
            yield return null;
        }
        src.Stop();
    }

    public static void Play(Sfx sfx, Vector3 position, float volumeScale = 1f)
    {
        Instance.PlayInternal(sfx, volumeScale);
    }

    public static void Play(Sfx sfx)
    {
        Instance.PlayInternal(sfx, 1f);
    }

    private void PlayInternal(Sfx sfx, float volumeScale)
    {
        if (!clips.TryGetValue(sfx, out AudioClip[] variants) || variants.Length == 0)
            return;

        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(sfx, out float last) && now - last < MinRepeatInterval)
            return;
        lastPlayed[sfx] = now;

        AudioSource src = GetFreeSource();
        if (src == null) return;

        float vol = volumes.TryGetValue(sfx, out float v) ? v : 0.8f;

        src.clip = variants[Random.Range(0, variants.Length)];
        src.volume = vol * volumeScale * MasterVolume;
        src.pitch = Random.Range(0.92f, 1.08f);
        src.Play();
    }

    private AudioSource GetFreeSource()
    {
        foreach (AudioSource s in pool)
            if (!s.isPlaying) return s;

        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }
}
