using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Ce que font les vraies mains du joueur (manettes posées, suivies par le casque) :
    /// où sont le bout de l'index, le bout du pouce et la paume, et si le joueur « pince » (pouce contre index).
    /// Les autres scripts lisent cet état (InteractionsMains, MontreConnectee) au lieu de parler eux-mêmes au casque.
    /// - Index 0 = main gauche, 1 = main droite.
    /// - Le poignet est donné dans un repère simple : vers l'avant = vers les doigts, vers le haut = le dos de la main.
    /// - Pour le test automatique (sans casque) : Simuler() remplace une main par des positions choisies.
    /// </summary>
    [DefaultExecutionOrder(-50)] // Mis à jour avant les scripts qui l'utilisent
    public class MainsJoueur : MonoBehaviour
    {
        /// <summary>L'état d'une main à l'image actuelle (positions dans la scène, en mètres).</summary>
        public struct EtatMain
        {
            public bool suivie;
            public Vector3 boutIndex, baseIndex, boutPouce, paume;
            /// <summary>Poignet : forward = vers les doigts, up = dos de la main.</summary>
            public Pose poignet;
            /// <summary>Pouce et index serrés.</summary>
            public bool pince;
            /// <summary>Vrai seulement à l'image où le pincement commence, ou finit.</summary>
            public bool pinceCommence, pinceFinie;

            public Vector3 PointDePince => (boutIndex + boutPouce) * 0.5f;
            /// <summary>La direction montrée par l'index.</summary>
            public Vector3 DirectionIndex
            {
                get
                {
                    Vector3 d = boutIndex - baseIndex;
                    return d.sqrMagnitude > 1e-6f ? d.normalized : poignet.forward;
                }
            }
        }

        public static MainsJoueur Instance { get; private set; }

        [Tooltip("Les objets des vraies mains : XR Origin > Camera Offset > Main gauche (suivi), puis Main droite (suivi).")]
        public XRHandTrackingEvents[] mains = new XRHandTrackingEvents[2];

        [Tooltip("En dessous de cette distance entre le bout du pouce et le bout de l'index, la main pince (en mètres).")]
        public float pinceDebut = 0.02f;
        [Tooltip("Au-dessus de cette distance, la main lâche (en mètres). Plus grand que le début : pas de clignotement.")]
        public float pinceFin = 0.045f;

        private readonly EtatMain[] etats = new EtatMain[2];
        private readonly bool[] simulee = new bool[2];
        private readonly EtatMain[] simulation = new EtatMain[2];

        private XRHandSubsystem sousSysteme;
        private static readonly List<XRHandSubsystem> SousSystemes = new List<XRHandSubsystem>();

        /// <summary>L'état de la main gauche (0) ou droite (1).</summary>
        public EtatMain Main(int cote) => etats[Mathf.Clamp(cote, 0, 1)];

        /// <summary>Vrai si au moins une vraie main est suivie (le joueur a posé ses manettes).</summary>
        public bool UneMainSuivie => etats[0].suivie || etats[1].suivie;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            for (int i = 0; i < 2; i++)
            {
                bool avant = etats[i].pince;
                EtatMain e = simulee[i] ? simulation[i] : Lire(i);
                if (!simulee[i])
                {
                    float ecart = Vector3.Distance(e.boutIndex, e.boutPouce);
                    e.pince = e.suivie && (avant ? ecart < pinceFin : ecart < pinceDebut);
                }
                e.pinceCommence = e.pince && !avant;
                e.pinceFinie = !e.pince && avant;
                etats[i] = e;
            }
        }

        // Positions des articulations données par le casque (XR Hands), placées dans la scène
        private EtatMain Lire(int cote)
        {
            var e = new EtatMain();
            XRHandTrackingEvents objet = mains != null && cote < mains.Length ? mains[cote] : null;
            if (objet == null || !objet.isActiveAndEnabled) return e;
            XRHandSubsystem systeme = SousSysteme();
            if (systeme == null) return e;
            XRHand main = cote == 0 ? systeme.leftHand : systeme.rightHand;
            if (!main.isTracked) return e;

            // Les articulations sont données dans le repère du joueur (Camera Offset), comme l'objet de la main
            Transform repere = objet.transform;
            if (!Articulation(main, XRHandJointID.IndexTip, repere, out e.boutIndex)) return e;
            if (!Articulation(main, XRHandJointID.ThumbTip, repere, out e.boutPouce)) return e;
            if (!Articulation(main, XRHandJointID.Wrist, repere, out Vector3 poignet)) return e;
            Articulation(main, XRHandJointID.IndexProximal, repere, out e.baseIndex);
            Articulation(main, XRHandJointID.Palm, repere, out e.paume);
            Articulation(main, XRHandJointID.MiddleProximal, repere, out Vector3 majeur);
            Articulation(main, XRHandJointID.LittleProximal, repere, out Vector3 auriculaire);

            e.poignet = PoseDuPoignet(cote, poignet, majeur, e.baseIndex, auriculaire);
            e.suivie = true;
            return e;
        }

        /// <summary>
        /// Le poignet dans un repère simple, calculé avec la forme de la main (sans dépendre des axes du casque) :
        /// forward = du poignet vers les doigts, up = le dos de la main.
        /// </summary>
        public static Pose PoseDuPoignet(int cote, Vector3 poignet, Vector3 baseMajeur, Vector3 baseIndex, Vector3 baseAuriculaire)
        {
            Vector3 doigts = baseMajeur - poignet;
            if (doigts.sqrMagnitude < 1e-6f) doigts = Vector3.forward;
            Vector3 versPouce = baseIndex - baseAuriculaire; // De l'auriculaire vers l'index : du côté du pouce
            // Main gauche paume vers le bas, doigts vers l'avant : le pouce est à droite et le dos de la main en haut
            Vector3 dos = Vector3.Cross(doigts, versPouce);
            if (cote == 1) dos = -dos;
            if (dos.sqrMagnitude < 1e-6f) dos = Vector3.up;
            return new Pose(poignet, Quaternion.LookRotation(doigts.normalized, dos.normalized));
        }

        private static bool Articulation(XRHand main, XRHandJointID id, Transform repere, out Vector3 position)
        {
            position = Vector3.zero;
            if (!main.GetJoint(id).TryGetPose(out Pose pose)) return false;
            position = repere.TransformPoint(pose.position);
            return true;
        }

        private XRHandSubsystem SousSysteme()
        {
            if (sousSysteme != null && sousSysteme.running) return sousSysteme;
            sousSysteme = null;
            SubsystemManager.GetSubsystems(SousSystemes);
            foreach (XRHandSubsystem s in SousSystemes)
            {
                if (!s.running) continue;
                sousSysteme = s;
                break;
            }
            return sousSysteme;
        }

        // --- Pour le test automatique, sans casque ---

        /// <summary>Remplace une main par une main imaginaire (test sans casque). Le pincement est donné tel quel.</summary>
        public void Simuler(int cote, Vector3 boutIndex, Vector3 boutPouce, Pose poignet, bool pince)
        {
            cote = Mathf.Clamp(cote, 0, 1);
            simulee[cote] = true;
            simulation[cote] = new EtatMain
            {
                suivie = true,
                boutIndex = boutIndex,
                boutPouce = boutPouce,
                baseIndex = boutIndex - poignet.forward * 0.08f,
                paume = poignet.position + poignet.forward * 0.05f,
                poignet = poignet,
                pince = pince
            };
        }

        /// <summary>Une main imaginaire qui pince (pouce collé à l'index) au point donné.</summary>
        public void SimulerPince(int cote, Vector3 point, bool pince)
        {
            var poignet = new Pose(point - Vector3.forward * 0.12f, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            Simuler(cote, point + Vector3.right * 0.005f, point - Vector3.right * 0.005f, poignet, pince);
        }

        /// <summary>Une main imaginaire que le casque ne voit plus (sortie du champ de ses caméras).</summary>
        public void SimulerPerte(int cote)
        {
            cote = Mathf.Clamp(cote, 0, 1);
            simulee[cote] = true;
            simulation[cote] = new EtatMain(); // suivie = false, pince = false
        }

        /// <summary>Fin du test : la main redevient celle du casque.</summary>
        public void ArreterSimulation(int cote)
        {
            simulee[Mathf.Clamp(cote, 0, 1)] = false;
        }

        public void ArreterSimulations()
        {
            simulee[0] = simulee[1] = false;
        }
    }
}
