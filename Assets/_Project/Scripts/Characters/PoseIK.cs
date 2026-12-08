using System;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// Petite cinématique inverse (IK à 2 os) posée par-dessus l'animation d'un personnage humanoïde :
    /// - ses mains et ses pieds vont vers des points donnés (ex. les mains de l'ambulancier sous les épaules de la victime,
    ///   ou sur le cadre de la civière qu'il pousse) ;
    /// - il peut s'accroupir : hanches plus bas, dos penché en avant, pieds qui restent au sol ;
    /// - la victime peut croiser les bras sur le ventre et serrer les jambes (pour être portée, puis sur la civière).
    /// Les poids passent doucement de 0 à 1 (pas de saut). Appliquée après l'Animator et la marche (LateUpdate, ordre 200).
    /// Si rien ne réécrit les os entre deux images (pas d'Animator), la pose de départ est gardée : l'effet ne s'accumule pas.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class PoseIK : MonoBehaviour
    {
        public enum Membre { MainGauche, MainDroite, PiedGauche, PiedDroit }

        [Tooltip("L'Animator humanoïde du personnage (vide = celui de cet objet ou d'un enfant).")]
        public Animator animateur;

        [Tooltip("Vitesse à laquelle les poids changent (par seconde) : 2,5 = environ 0,4 s pour passer de 0 à 1.")]
        public float vitessePoids = 2.5f;

        [Tooltip("Accroupi à fond : les hanches descendent de cette part de leur hauteur.")]
        [Range(0f, 0.8f)]
        public float abaissement = 0.5f;

        [Tooltip("Accroupi à fond : le dos se penche en avant de cet angle (en degrés).")]
        public float inclinaison = 45f;

        /// <summary>De 0 (debout) à 1 (accroupi, penché en avant).</summary>
        public float Accroupi => accroupi.valeur;
        /// <summary>De 0 à 1 : les bras croisés sur le ventre (victime).</summary>
        public float BrasCroises => brasCroises.valeur;
        /// <summary>De 0 à 1 : les jambes serrées (victime).</summary>
        public float JambesSerrees => jambesSerrees.valeur;
        /// <summary>Le poids actuel d'une main ou d'un pied qui vise un point.</summary>
        public float Poids(Membre m) => cibles[(int)m].poids.valeur;

        private struct Poids01
        {
            public float valeur, cible;
            public void Avancer(float pas) => valeur = Mathf.MoveTowards(valeur, cible, pas);
        }

        private class Cible
        {
            public Func<Vector3> point, indice;
            public Poids01 poids;
        }

        private readonly Cible[] cibles = { new Cible(), new Cible(), new Cible(), new Cible() };
        private Poids01 accroupi, brasCroises, jambesSerrees;

        // Les os touchés : bras (haut, avant-bras, main), jambes (cuisse, tibia, pied), dos, hanches
        private Transform[,] chaines;
        private Transform hanches, dos, poitrine, tete;
        private Transform[] touches;
        private Quaternion[] bases, appliquees;
        private Vector3 baseHanches, hanchesAppliquees;
        private bool aEcrit, pret;

        private void Awake() => Preparer();

        private bool Preparer()
        {
            if (pret) return true;
            if (animateur == null) animateur = GetComponentInChildren<Animator>();
            if (animateur == null || !animateur.isHuman) return false;
            chaines = new Transform[4, 3]
            {
                { Os(HumanBodyBones.LeftUpperArm), Os(HumanBodyBones.LeftLowerArm), Os(HumanBodyBones.LeftHand) },
                { Os(HumanBodyBones.RightUpperArm), Os(HumanBodyBones.RightLowerArm), Os(HumanBodyBones.RightHand) },
                { Os(HumanBodyBones.LeftUpperLeg), Os(HumanBodyBones.LeftLowerLeg), Os(HumanBodyBones.LeftFoot) },
                { Os(HumanBodyBones.RightUpperLeg), Os(HumanBodyBones.RightLowerLeg), Os(HumanBodyBones.RightFoot) },
            };
            hanches = Os(HumanBodyBones.Hips);
            dos = Os(HumanBodyBones.Spine);
            poitrine = Os(HumanBodyBones.UpperChest);
            if (poitrine == null) poitrine = Os(HumanBodyBones.Chest);
            if (poitrine == null) poitrine = dos;
            tete = Os(HumanBodyBones.Head);
            foreach (Transform t in chaines) if (t == null) return false;
            if (hanches == null || dos == null || tete == null) return false;
            touches = new[]
            {
                dos,
                chaines[0, 0], chaines[0, 1], chaines[1, 0], chaines[1, 1],
                chaines[2, 0], chaines[2, 1], chaines[3, 0], chaines[3, 1],
            };
            bases = new Quaternion[touches.Length];
            appliquees = new Quaternion[touches.Length];
            pret = true;
            return true;
        }

        private Transform Os(HumanBodyBones os) => animateur.GetBoneTransform(os);

        // --- Ce que demandent les autres scripts ---

        /// <summary>Une main ou un pied va vers un point (recalculé à chaque image). L'indice dit où plier le coude ou le genou.</summary>
        public void Viser(Membre m, Func<Vector3> point, Func<Vector3> indice, float poids = 1f)
        {
            Cible c = cibles[(int)m];
            c.point = point;
            c.indice = indice;
            c.poids.cible = Mathf.Clamp01(poids);
        }

        /// <summary>La main ou le pied revient doucement à l'animation.</summary>
        public void Relacher(Membre m) => cibles[(int)m].poids.cible = 0f;

        /// <summary>S'accroupir : 0 = debout, 1 = accroupi et penché en avant.</summary>
        public void Accroupir(float valeur) => accroupi.cible = Mathf.Clamp01(valeur);

        public void CroiserLesBras(bool oui) => brasCroises.cible = oui ? 1f : 0f;

        public void SerrerLesJambes(bool oui) => jambesSerrees.cible = oui ? 1f : 0f;

        /// <summary>Tout revient à l'animation : doucement, ou tout de suite (remise à zéro).</summary>
        public void ToutRelacher(bool toutDeSuite = false)
        {
            foreach (Cible c in cibles)
            {
                c.poids.cible = 0f;
                if (toutDeSuite) c.poids.valeur = 0f;
            }
            accroupi.cible = brasCroises.cible = jambesSerrees.cible = 0f;
            if (!toutDeSuite) return;
            accroupi.valeur = brasCroises.valeur = jambesSerrees.valeur = 0f;
            if (pret && aEcrit) Remettre();
        }

        // --- Chaque image, après l'animation ---

        private void LateUpdate()
        {
            if (!Preparer()) return;
            float pas = vitessePoids * Time.deltaTime;
            bool actif = false;
            foreach (Cible c in cibles)
            {
                c.poids.Avancer(pas);
                actif |= c.poids.valeur > 0f && c.point != null;
            }
            accroupi.Avancer(pas);
            brasCroises.Avancer(pas);
            jambesSerrees.Avancer(pas);
            actif |= accroupi.valeur > 0f || brasCroises.valeur > 0f || jambesSerrees.valeur > 0f;

            if (!actif)
            {
                if (aEcrit) Remettre(); // Dernière image : la pose de l'animation revient
                return;
            }

            LireLesBases();
            Appliquer();
            for (int i = 0; i < touches.Length; i++) appliquees[i] = touches[i].localRotation;
            hanchesAppliquees = hanches.localPosition;
            aEcrit = true;
        }

        // La pose « sans IK » : celle que l'Animator vient d'écrire, ou, si personne n'a réécrit les os, celle d'avant notre passage
        private void LireLesBases()
        {
            for (int i = 0; i < touches.Length; i++)
            {
                Quaternion q = touches[i].localRotation;
                if (!aEcrit || Mathf.Abs(Quaternion.Dot(q, appliquees[i])) < 0.999999f) bases[i] = q;
                touches[i].localRotation = bases[i];
            }
            Vector3 p = hanches.localPosition;
            if (!aEcrit || (p - hanchesAppliquees).sqrMagnitude > 1e-10f) baseHanches = p;
            hanches.localPosition = baseHanches;
        }

        private void Remettre()
        {
            for (int i = 0; i < touches.Length; i++)
                if (Mathf.Abs(Quaternion.Dot(touches[i].localRotation, appliquees[i])) >= 0.999999f) touches[i].localRotation = bases[i];
            if ((hanches.localPosition - hanchesAppliquees).sqrMagnitude <= 1e-10f) hanches.localPosition = baseHanches;
            aEcrit = false;
        }

        private void Appliquer()
        {
            Vector3 avant = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (avant.sqrMagnitude < 0.0001f) avant = Vector3.forward;
            avant.Normalize();
            Vector3 droite = Vector3.Cross(Vector3.up, avant);

            // 1. S'accroupir : les pieds restent où ils sont, les hanches descendent, le dos se penche
            if (accroupi.valeur > 0f)
            {
                Vector3 piedG = chaines[2, 2].position, piedD = chaines[3, 2].position;
                float sol = Mathf.Min(piedG.y, piedD.y);
                float w = Lisse(accroupi.valeur);
                hanches.position -= Vector3.up * (Mathf.Max(0f, hanches.position.y - sol) * abaissement * w);
                dos.rotation = Quaternion.AngleAxis(inclinaison * w, droite) * dos.rotation;
                Vector3 genoux = avant * 0.6f + Vector3.up * 0.3f;
                Resoudre(2, piedG, piedG + genoux, 1f);
                Resoudre(3, piedD, piedD + genoux, 1f);
            }

            // 2. La victime : jambes serrées, bras croisés sur le ventre
            Vector3 versTete = (tete.position - hanches.position).normalized;
            Vector3 versDroite = (chaines[1, 0].position - chaines[0, 0].position).normalized;
            Vector3 devant = Vector3.Cross(versDroite, versTete).normalized; // Le ventre (vers le ciel quand elle est couchée)
            if (jambesSerrees.valeur > 0f)
            {
                float w = Lisse(jambesSerrees.valeur);
                Vector3 milieu = (chaines[2, 2].position + chaines[3, 2].position) * 0.5f;
                Resoudre(2, milieu - versDroite * 0.09f, chaines[2, 1].position + devant * 0.4f, w);
                Resoudre(3, milieu + versDroite * 0.09f, chaines[3, 1].position + devant * 0.4f, w);
            }
            if (brasCroises.valeur > 0f)
            {
                float w = Lisse(brasCroises.valeur);
                Vector3 ventre = Vector3.Lerp(hanches.position, poitrine.position, 0.55f) + devant * 0.13f;
                Vector3 coudeG = chaines[0, 0].position - versDroite * 0.22f - versTete * 0.22f + devant * 0.04f;
                Vector3 coudeD = chaines[1, 0].position + versDroite * 0.22f - versTete * 0.22f + devant * 0.04f;
                Resoudre(0, ventre + versDroite * 0.07f + versTete * 0.03f, coudeG, w);
                Resoudre(1, ventre - versDroite * 0.07f - versTete * 0.02f + devant * 0.03f, coudeD, w);
            }

            // 3. Les points demandés par les autres scripts
            for (int m = 0; m < 4; m++)
            {
                Cible c = cibles[m];
                if (c.poids.valeur <= 0f || c.point == null) continue;
                Vector3 indice = c.indice != null ? c.indice() : chaines[m, 1].position;
                Resoudre(m, c.point(), indice, Lisse(c.poids.valeur));
            }
        }

        private static float Lisse(float k) => Mathf.SmoothStep(0f, 1f, k);

        private void Resoudre(int membre, Vector3 cible, Vector3 indice, float poids)
        {
            Resoudre(chaines[membre, 0], chaines[membre, 1], chaines[membre, 2], cible, indice, poids);
        }

        /// <summary>
        /// IK à 2 os : le haut (épaule, hanche) tourne pour que l'articulation du milieu (coude, genou) aille à sa place,
        /// puis le milieu tourne pour que le bout (main, pied) touche la cible (ou s'en approche au plus près).
        /// </summary>
        public static void Resoudre(Transform a, Transform b, Transform c, Vector3 cible, Vector3 indice, float poids)
        {
            if (poids <= 0f || a == null || b == null || c == null) return;
            Quaternion qa = a.localRotation, qb = b.localRotation;
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float ab = (pb - pa).magnitude, bc = (pc - pb).magnitude;
            Vector3 versCible = cible - pa;
            if (ab < 1e-4f || bc < 1e-4f || versCible.sqrMagnitude < 1e-8f) return;
            float d = Mathf.Clamp(versCible.magnitude, Mathf.Abs(ab - bc) + 1e-3f, ab + bc - 1e-3f);
            Vector3 dir = versCible.normalized;
            Vector3 plie = Vector3.ProjectOnPlane(indice - pa, dir);
            if (plie.sqrMagnitude < 1e-8f) plie = Vector3.ProjectOnPlane(pb - pa, dir);
            if (plie.sqrMagnitude < 1e-8f) return;
            plie.Normalize();

            float cosA = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
            float angle = Mathf.Acos(cosA);
            Vector3 nouveauB = pa + (dir * Mathf.Cos(angle) + plie * Mathf.Sin(angle)) * ab;
            a.rotation = Quaternion.FromToRotation(pb - pa, nouveauB - pa) * a.rotation;
            Vector3 nouveauC = pa + dir * d;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, nouveauC - b.position) * b.rotation;

            if (poids < 1f)
            {
                a.localRotation = Quaternion.Slerp(qa, a.localRotation, poids);
                b.localRotation = Quaternion.Slerp(qb, b.localRotation, poids);
            }
        }
    }
}
