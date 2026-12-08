using System;
using System.Collections.Generic;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// Fait marcher un personnage Mixamo sans fichier d'animation : il suit une liste de points au sol,
    /// se tourne dans la direction de marche, et balance jambes et bras (rotation des os).
    /// Suffisant pour un passant ou un ambulancier, et très peu coûteux.
    /// Repris de la version de la copie du projet (23 novembre) ; les os sont maintenant trouvés tout seuls.
    /// </summary>
    public class ProceduralWalker : MonoBehaviour
    {
        [SerializeField] float speed = 1.5f;
        [SerializeField] float turnSpeed = 360f;
        [Tooltip("Pas par seconde.")]
        [SerializeField] float stepRate = 1.9f;
        [SerializeField] float legSwing = 28f;
        [SerializeField] float kneeBend = 35f;
        [SerializeField] float armSwing = 22f;

        [Header("Os (vides = trouvés automatiquement grâce au squelette Humanoid)")]
        [SerializeField] Transform leftUpLeg;
        [SerializeField] Transform rightUpLeg;
        [SerializeField] Transform leftLeg;
        [SerializeField] Transform rightLeg;
        [SerializeField] Transform leftArm;
        [SerializeField] Transform rightArm;

        public bool IsWalking { get; private set; }

        bool marcheGuidee;
        /// <summary>
        /// Il marche sur place (jambes et bras qui balancent) pendant qu'un autre script le déplace :
        /// par exemple l'ambulancier qui pousse la civière avec le joueur.
        /// </summary>
        public bool MarcheGuidee
        {
            get => marcheGuidee;
            set
            {
                if (marcheGuidee && !value && !IsWalking) RestPose();
                marcheGuidee = value;
            }
        }

        readonly Queue<Vector3> path = new Queue<Vector3>();
        Action onArrived;
        float phase;
        float tripSpeed; // Vitesse du trajet en cours (0 = vitesse normale)
        Transform[] bones;
        Quaternion[] rest;
        Animator animator;

        // Avec une animation (ex. Idle), les os sont réécrits à chaque image : le balancement s'ajoute
        // par-dessus. Sans animation, on repart de la pose de départ.
        bool Anime => animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.avatar != null && animator.avatar.isHuman)
            {
                if (leftUpLeg == null) leftUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                if (rightUpLeg == null) rightUpLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (leftLeg == null) leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                if (rightLeg == null) rightLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                if (leftArm == null) leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                if (rightArm == null) rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }

            // L'animation doit réécrire les os à chaque image, même hors de la vue : sinon le balancement s'additionnerait
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            bones = new[] { leftUpLeg, rightUpLeg, leftLeg, rightLeg, leftArm, rightArm };
            rest = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) rest[i] = bones[i].localRotation;
        }

        /// <summary>
        /// Marche jusqu'au dernier point de la liste, puis appelle <paramref name="arrived"/>.
        /// <paramref name="vitesse"/> (m/s, facultatif) : plus vite pour courir, les pas s'accélèrent et s'allongent.
        /// </summary>
        public void WalkTo(IEnumerable<Vector3> points, Action arrived = null, float vitesse = 0f)
        {
            path.Clear();
            foreach (var p in points) path.Enqueue(p);
            onArrived = arrived;
            tripSpeed = vitesse;
            IsWalking = path.Count > 0;
            if (!IsWalking) arrived?.Invoke();
        }

        public void Stop()
        {
            marcheGuidee = false;
            path.Clear();
            onArrived = null;
            IsWalking = false;
            tripSpeed = 0f;
            RestPose();
        }

        float CurrentSpeed => tripSpeed > 0f ? tripSpeed : speed;
        float Allure => Mathf.Max(1f, CurrentSpeed / Mathf.Max(0.1f, speed)); // 1 = marche, 2 = course

        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            Stop();
            transform.SetPositionAndRotation(position, rotation);
        }

        public void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        void Update()
        {
            if (!IsWalking)
            {
                if (marcheGuidee) phase += Time.deltaTime * stepRate * Mathf.PI;
                return;
            }

            Vector3 target = path.Peek();
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude < 0.08f)
            {
                path.Dequeue();
                if (path.Count == 0)
                {
                    IsWalking = false;
                    tripSpeed = 0f;
                    RestPose();
                    var callback = onArrived;
                    onArrived = null;
                    callback?.Invoke();
                }
                return;
            }

            Quaternion look = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
            // On n'avance que si on est à peu près tourné vers la cible (pas de glissade de côté).
            if (Quaternion.Angle(transform.rotation, look) < 50f)
            {
                float stepDistance = Mathf.Min(CurrentSpeed * Time.deltaTime, toTarget.magnitude);
                transform.position += transform.forward * stepDistance;
            }
            phase += Time.deltaTime * stepRate * Mathf.Sqrt(Allure) * Mathf.PI; // En courant : pas plus rapides…
        }

        void LateUpdate()
        {
            if ((!IsWalking && !marcheGuidee) || bones == null) return;
            float s = Mathf.Sin(phase);
            float ampleur = Mathf.Min(Allure, 1.6f); // … et plus amples
            Swing(0, s * legSwing * ampleur);
            Swing(1, -s * legSwing * ampleur);
            Swing(2, Mathf.Max(0f, s) * kneeBend * ampleur);
            Swing(3, Mathf.Max(0f, -s) * kneeBend * ampleur);
            Swing(4, -s * armSwing * ampleur);
            Swing(5, s * armSwing * ampleur);
        }

        void Swing(int index, float angle)
        {
            var bone = bones[index];
            if (bone == null) return;
            // Pas de retour à la pose de départ quand une animation tourne : au démarrage (Awake),
            // l'animation n'a pas encore joué et cette pose est la pose en T du modèle.
            if (!Anime) bone.localRotation = rest[index];
            bone.Rotate(transform.right, angle, Space.World);
        }

        void RestPose()
        {
            if (bones == null || Anime) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].localRotation = rest[i];
        }
    }
}
