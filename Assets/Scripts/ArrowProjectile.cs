
using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    public float speed = 8f;
    public int damage = 70;
    public float lifeTime = 5f;

    private Transform target;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        Destroy(gameObject, lifeTime);
    }


    private void Update()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 direction = target.position - transform.position;

        transform.position = Vector3.MoveTowards(
            transform.position,
            target.position,
            speed * Time.deltaTime
        );

        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.FromToRotation(
        Vector3.up,
        direction.normalized
    );

        if (direction.magnitude <= speed * Time.deltaTime + 0.05f)
        {
            HitTarget();
        }
    }


    private void HitTarget()
    {
        if (target == null)
            return;

        VfxLibrary.HitSpark(transform.position, false);
        GameAudio.Play(GameAudio.Sfx.ArrowHit, transform.position);

        UnitHealth unitHealth = target.GetComponent<UnitHealth>();

        if (unitHealth != null)
        {
            unitHealth.TakeDamage(damage);
        }
        else
        {
            BuildingHealth buildingHealth =
                target.GetComponent<BuildingHealth>();

            if (buildingHealth != null)
            {
                buildingHealth.TakeDamage(damage);
            }
        }

        Destroy(gameObject);
    }
}
