
using UnityEngine;

public class MatchTimer : MonoBehaviour
{
    public float matchDuration = 240f;
    public float timeRemaining;

    private void Start()
    {
        timeRemaining = matchDuration;
    }

    public bool IsFinalMinute => timeRemaining <= 60f;

    private bool finalMinuteAnnounced;

    private void Update()
    {
        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            return;
        }

        timeRemaining -= Time.deltaTime;

        // Остання хвилина: подвійна енергія — сигнал і пришвидшена музика.
        if (!finalMinuteAnnounced && IsFinalMinute)
        {
            finalMinuteAnnounced = true;
            GameAudio.Play(GameAudio.Sfx.FinalMinute);
            GameAudio.Instance.SetFinalMinute(true);
        }
    }
}
