
using UnityEngine;

public class MatchTimer : MonoBehaviour
{
    public float matchDuration = 240f;
    public float timeRemaining;

    private void Start()
    {
        timeRemaining = matchDuration;
    }

    private void Update()
    {
        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            return;
        }

        timeRemaining -= Time.deltaTime;
    }
}
