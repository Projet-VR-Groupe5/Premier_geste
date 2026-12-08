using System.Collections;
using System.Collections.Generic;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// La nouvelle fin du scénario (étape Fin), après le choc du DEA :
    /// 1. L'ambulance se gare, la civière sort par les portes arrière ; l'ambulancier masse (il prend le relais).
    /// 2. Le cœur repart : l'ambulancier va chercher la civière et la pose à côté de la victime.
    /// 3. Le joueur prend les jambes (poignée verte), l'ambulancier, penché, glisse ses mains sous les épaules : « À trois, on soulève ! »
    ///    Une main perdue une fraction de seconde (suivi des mains) ne fait pas recommencer le compte.
    ///    La victime croise les bras, monte, passe en arc au-dessus de la civière en tournant un peu, puis s'y pose
    ///    bien alignée (tête sur l'oreiller, pieds sur la civière) ; la poignée reste dans la main du joueur, ses jambes
    ///    suivent un peu la hauteur de sa main. Les sangles se posent par-dessus le corps.
    /// 4. Le joueur pousse la civière (poignée verte au pied) jusqu'aux portes arrière : il avance avec elle,
    ///    l'ambulancier marche à côté, une main sur le bord de la civière.
    /// 5. La civière monte dans l'ambulance ; le fondu au noir commence pendant qu'elle glisse à l'intérieur.
    ///    Le joueur est assis à l'arrière, à côté de l'ambulancier, qui lui dit « Bon travail, tu lui as sauvé la vie. »
    ///    Puis le bilan et la voix de fin.
    /// Pendant toute la fin : bruit de la ville et moteur de l'ambulance au ralenti ; l'ambulancier parle pendant le relais.
    /// L'étape reste « Fin » du début à la fin : les numéros d'étapes ne changent pas.
    /// Tout est remis à sa place quand on quitte l'étape Fin (accueil, rejouer).
    /// </summary>
    [DefaultExecutionOrder(-90)] // Remet la victime par terre avant que l'accident ne la relève (retour à l'accueil)
    public class Evacuation : MonoBehaviour
    {
        public enum Phase { Aucune, Relais, Civiere, Soulever, Pousser, Chargement, Interieur, Terminee }

        public static Evacuation Instance { get; private set; }

        [Header("Les personnages")]
        public Ambulancier ambulancier;
        [Tooltip("La victime (son objet racine, avec l'Animator).")]
        public Transform victime;
        public PlacerJoueur placerJoueur;
        public BilanController bilan;

        [Header("La civière (avant = côté tête, posée au sol)")]
        public Transform civiere;
        [Tooltip("Le dessus du matelas : la victime y est attachée.")]
        public Transform ancre;
        [Tooltip("Les pieds et les roues (pivot sous le cadre) : ils se replient quand la civière monte dans l'ambulance.")]
        public Transform pieds;
        [Tooltip("Les sangles orange : elles apparaissent quand la victime est posée sur la civière.")]
        public GameObject sangles;
        public Poignee poigneeJambes;
        public Poignee poigneePousser;
        [Tooltip("Petits bruits de la civière (sangles, roues).")]
        public AudioSource sonCiviere;

        [Header("L'intérieur de l'ambulance (loin de la rue, caché jusqu'au fondu)")]
        public GameObject interieur;
        public Transform interieurCiviere;
        public Transform interieurAmbulancier;
        public Transform interieurJoueur;
        [Tooltip("Le moteur, entendu de l'intérieur.")]
        public AudioSource sonRoute;
        [Tooltip("La sirène, étouffée par la carrosserie.")]
        public AudioSource sireneInterieur;
        [Tooltip("Le bip du moniteur cardiaque : son cœur bat.")]
        public AudioSource moniteur;

        [Header("Réglages")]
        [Tooltip("Combien de temps l'ambulancier masse avant que le cœur reparte (en secondes).")]
        public float dureeRelais = 12f;
        [Tooltip("Vitesse de la civière quand l'ambulancier l'amène (m/s).")]
        public float vitesseCiviere = 1.1f;
        [Tooltip("Vitesse de la civière quand le joueur la pousse (m/s) : le joueur avance avec elle.")]
        public float vitessePousser = 0.9f;
        [Tooltip("Hauteur du dessus du matelas, depuis le sol (m).")]
        public float hauteurMatelas = 0.82f;
        public float demiLongueurCiviere = 1f;
        [Tooltip("Hauteur dont la civière monte pour entrer dans l'ambulance (pieds repliés).")]
        public float hauteurPlancher = 0.4f;
        [Tooltip("Pendant le « un, deux, trois », la main peut lâcher la poignée (suivi perdu) pendant ce temps sans faire recommencer le compte (s).")]
        public float toleranceLacher = 0.45f;
        [Tooltip("Largeur du cadre de la civière (m) : l'ambulancier y pose les mains.")]
        public float largeurCiviere = 0.56f;
        [Tooltip("Volume du bruit de la ville pendant la fin (0 = rien).")]
        [Range(0f, 1f)] public float volumeVille = 0.22f;

        [Header("Ce que dit l'ambulancier")]
        public string repliqueCoeur = "Son cœur est reparti, il respire ! Je vais chercher la civière.";
        public string repliqueSoulever = "Aide-moi à le mettre sur la civière : prends-le par les jambes, la poignée verte.";
        public string repliqueTrois = "Je prends les épaules. À trois, on soulève : un… deux… trois !";
        public string repliqueTiens = "Garde bien ses jambes, on recommence : un… deux… trois !";
        public string repliquePousser = "Bien joué ! Pousse la civière jusqu'à l'ambulance : prends la poignée verte.";
        public string repliqueMonter = "Monte avec nous, on l'emmène à l'hôpital !";
        public string repliqueFin = "Bon travail, tu lui as sauvé la vie.";
        [Tooltip("Ce qu'il dit en massant (pendant le relais), une réplique toutes les 5 secondes environ.")]
        public string[] repliquesRelais =
        {
            "Je continue le massage. Tu as bien fait : appeler, masser fort, le DEA… c'est ce qui lui donne une chance.",
            "Le choc a été donné à temps. Encore quelques compressions… je sens quelque chose.",
        };
        public string repliqueRoute = "Doucement… On y est presque.";

        /// <summary>Où on en est de l'évacuation.</summary>
        public Phase EtapeEvacuation { get; private set; }
        /// <summary>La victime est posée (et attachée) sur la civière.</summary>
        public bool PatientSurLaCiviere { get; private set; }
        /// <summary>De 0 à 1 : la civière poussée jusqu'à l'ambulance.</summary>
        public float Progression { get; private set; }
        /// <summary>Pendant le « un, deux, trois » : la plus longue perte de la poignée qui n'a pas fait recommencer le compte (s).</summary>
        public float PlusLonguePerteToleree { get; private set; }
        /// <summary>Pendant le passage sur la civière : le plus grand écart entre la poignée des jambes et la main qui la tient (m).</summary>
        public float EcartPoigneeMain { get; private set; }
        /// <summary>Pendant le passage sur la civière : l'ambulancier s'est penché, mains sous les épaules de la victime.</summary>
        public bool AmbulancierPenche { get; private set; }
        /// <summary>Pendant que l'ambulancier amène la civière : ses deux mains la tiennent (il la pousse, elle ne le suit pas toute seule).</summary>
        public bool AmbulancierTientLaCiviere { get; private set; }

        /// <summary>Vrai quand l'ambulancier a amené la civière en la tenant à deux mains (pour les vérifications).</summary>
        public bool CiviereAmeneeEnLaTenant { get; private set; }
        /// <summary>La pose de la victime (bras croisés, jambes serrées) et celle de l'ambulancier (penché, mains).</summary>
        public PoseIK PoseVictime => poseVictime;
        public PoseIK PoseAmbulancier => poseAmbulancier;

        /// <summary>Tout est en place pour la nouvelle fin (sinon : l'ancienne, bilan tout de suite).</summary>
        public bool Prete => ambulancier != null && ambulancier.personnage != null && ambulancier.pointArrivee != null
                             && ambulancier.ambulance != null && victime != null && civiere != null && ancre != null
                             && poigneeJambes != null && poigneePousser != null
                             && interieur != null && interieurCiviere != null && interieurJoueur != null;

        /// <summary>Le bilan et la voix de fin attendent la fin de l'évacuation.</summary>
        public static bool AttendLaFin => Instance != null && Instance.isActiveAndEnabled && Instance.Prete;

        private Transform parentVictime;
        private Pose victimeAuSol;
        private bool victimeDeplacee;
        private Pose civiereRangee;
        private Vector3 taillePieds = Vector3.one, placePieds;
        private Coroutine deroulement, battements;
        private XROrigin origine;
        private PoseIK poseVictime, poseAmbulancier;
        private AudioSource sonVille, moteurDehors;
        private Vector3[] taillesSangles;

        // La victime couchée : sa tête, ses pieds, son axe (pieds → tête), le côté de l'ambulancier
        private struct Corps
        {
            public Vector3 tete, pieds, centre, jambes, axe, cote;
            public float sol;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Évacuation] Une deuxième Evacuation a été trouvée : elle est ignorée.", this);
                enabled = false;
                return;
            }
            Instance = this;
            if (victime != null) parentVictime = victime.parent;
            if (civiere != null) civiereRangee = new Pose(civiere.position, civiere.rotation);
            if (pieds != null)
            {
                taillePieds = pieds.localScale;
                placePieds = pieds.localPosition;
            }
            if (placerJoueur != null) origine = placerJoueur.origine;
            if (origine == null) origine = FindAnyObjectByType<XROrigin>();
            if (victime != null) poseVictime = PoseDe(victime);
            if (ambulancier != null && ambulancier.personnage != null) poseAmbulancier = PoseDe(ambulancier.personnage.transform);
            if (sangles != null)
            {
                taillesSangles = new Vector3[sangles.transform.childCount];
                for (int i = 0; i < taillesSangles.Length; i++) taillesSangles[i] = sangles.transform.GetChild(i).localScale;
            }
        }

        // La pose (IK) d'un personnage : posée par l'installateur, ajoutée ici sinon
        private static PoseIK PoseDe(Transform racine)
        {
            Animator animateur = racine.GetComponentInChildren<Animator>(true);
            if (animateur == null) return null;
            PoseIK pose = animateur.GetComponent<PoseIK>();
            if (pose == null) pose = animateur.gameObject.AddComponent<PoseIK>();
            pose.animateur = animateur;
            return pose;
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ScenarioManager scenario = ScenarioManager.Instance;
            if (scenario == null || scenario.CurrentStep != ScenarioStepId.End) Reinitialiser(true);
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            // Retour à l'accueil : la victime est seulement détachée de la civière (l'accident la remet debout) ;
            // sinon (rejouer, recommencer la fin) elle revient couchée par terre, là où elle était
            Reinitialiser(step != ScenarioStepId.Welcome);
            if (step == ScenarioStepId.End && Prete) deroulement = StartCoroutine(Deroulement());
        }

        // --- Le déroulement ---

        private IEnumerator Deroulement()
        {
            EtapeEvacuation = Phase.Relais;
            CiviereAmeneeEnLaTenant = false;
            ProceduralWalker ambulancierMarche = ambulancier.personnage;

            // 1. L'ambulancier descend de l'ambulance garée : la civière sort par les portes arrière
            yield return new WaitUntil(() => ambulancierMarche.gameObject.activeSelf);
            yield return new WaitForSeconds(1.5f); // Il s'éloigne un peu des portes
            civiere.gameObject.SetActive(true);
            DemarrerAmbiance();
            yield return SortirCiviere();

            // Il masse un moment (le relais), en parlant au joueur, puis le cœur repart
            float limite = Time.time + 30f;
            yield return new WaitUntil(() => ambulancier.EnTrainDeMasser || Time.time > limite);
            float finRelais = Time.time + dureeRelais, prochaine = Time.time + 4.5f;
            int replique = 0;
            while (Time.time < finRelais)
            {
                if (repliquesRelais != null && replique < repliquesRelais.Length && Time.time >= prochaine && finRelais - Time.time > 2f)
                {
                    Dire(repliquesRelais[replique++], 4.5f);
                    prochaine = Time.time + 5f;
                }
                yield return null;
            }
            ambulancier.ArreterMassage();
            Dire(repliqueCoeur, 5f);
            yield return new WaitForSeconds(1.2f); // Il se relève

            // 2. Il va chercher la civière et la pose à côté de la victime
            EtapeEvacuation = Phase.Civiere;
            if (!Mesurer(out Corps corps))
            {
                Debug.LogWarning("[Évacuation] Impossible de trouver la tête et les pieds de la victime : la fin passe directement au bilan.", this);
                Finir();
                yield break;
            }
            float coteAmbulancier = Mathf.Sign(Vector3.Dot(ambulancier.pointArrivee.position - corps.centre, corps.cote));
            if (coteAmbulancier == 0f) coteAmbulancier = 1f;
            Vector3 placeCiviere = Au(corps.centre + corps.cote * (coteAmbulancier * 0.95f), corps.sol);

            // Elle arrive le long du corps (par le bout le plus proche : tête ou pieds) : l'ambulancier, qui marche devant,
            // ne passe jamais sur la victime
            float bout = Vector3.Dot(civiere.position - corps.centre, corps.axe) >= 0f ? 1f : -1f;
            Vector3 avantPlace = placeCiviere + corps.axe * (bout * (Vector3.Distance(corps.tete, corps.pieds) * 0.5f + 1.1f));
            List<Vector3> trajet = new List<Vector3> { civiere.position };
            trajet.AddRange(Contourner(civiere.position, avantPlace, corps, 1f, 0.45f));
            trajet.Add(placeCiviere);
            Vector3 premierPas = Vector3.ProjectOnPlane(trajet[1] - trajet[0], Vector3.up);
            if (premierPas.sqrMagnitude < 0.0001f) premierPas = Vector3.ProjectOnPlane(placeCiviere - civiere.position, Vector3.up);
            premierPas.Normalize();
            // Il se met derrière la civière pour la pousser (elle ne le suit plus toute seule)
            Vector3 priseCiviere = Derriere(civiere.position, civiere.rotation, premierPas);

            Vector3 dehors = Au(ambulancierMarche.transform.position + corps.cote * (coteAmbulancier * 0.5f), ambulancierMarche.transform.position.y);
            List<Vector3> aller = new List<Vector3> { dehors };
            aller.AddRange(Contourner(dehors, Au(priseCiviere, dehors.y), corps, 0.45f, 0.45f));
            yield return Marcher(aller, ambulancier.vitesse);
            yield return TirerCiviere(trajet, Quaternion.LookRotation(corps.axe, Vector3.up));

            // 3. Il va à la tête, se penche et glisse ses mains sous les épaules ; le joueur prend les jambes : « À trois, on soulève ! »
            EtapeEvacuation = Phase.Soulever;
            // Assez près de la tête pour que ses mains atteignent les épaules quand il se penche
            Vector3 epaules = Au(corps.tete + corps.axe * 0.28f, ambulancierMarche.transform.position.y);
            Vector3 depart = ambulancierMarche.transform.position;
            yield return Marcher(Contourner(depart, epaules, corps, 0.3f, 0.45f), ambulancier.vitesse);
            ambulancierMarche.FaceTowards(corps.centre);
            PrendreLesEpaules();

            poigneeJambes.transform.SetPositionAndRotation(corps.jambes + Vector3.up * 0.04f, Quaternion.LookRotation(corps.axe, Vector3.up));
            poigneeJambes.Activer(true);
            Dire(repliqueSoulever);
            bool dejaCompte = false;
            PlusLonguePerteToleree = 0f;
            while (true)
            {
                yield return new WaitUntil(() => poigneeJambes.Tenue);
                Dire(dejaCompte ? repliqueTiens : repliqueTrois, 4f);
                dejaCompte = true;
                // Le suivi des mains peut perdre la main une fraction de seconde : le compte continue
                float trois = Time.time + 2.6f, perdue = 0f;
                while (Time.time < trois && perdue < toleranceLacher)
                {
                    perdue = poigneeJambes.Tenue ? 0f : perdue + Time.deltaTime;
                    if (perdue > PlusLonguePerteToleree && perdue < toleranceLacher) PlusLonguePerteToleree = perdue;
                    yield return null;
                }
                if (perdue < toleranceLacher) break;
                Dire(repliqueSoulever); // Vraiment lâchée pendant le compte : on attend qu'il la reprenne
            }
            yield return Soulever(corps);

            // 4. Le joueur pousse la civière jusqu'aux portes arrière
            EtapeEvacuation = Phase.Pousser;
            Portes(out Vector3 portes, out Vector3 avance);
            yield return Marcher(new List<Vector3> { PlaceAccompagnateur() }, ambulancier.vitesse);
            TenirLeBord(true);
            Dire(repliquePousser);
            poigneePousser.Activer(true);
            Vector3 entree = portes - avance * (demiLongueurCiviere + 0.3f);
            Vector3 approche = portes - avance * (demiLongueurCiviere + 2.4f);
            yield return Pousser(new List<Vector3> { civiere.position, approche, entree }, Quaternion.LookRotation(avance, Vector3.up));

            // 5. La civière monte dans l'ambulance, puis le joueur
            EtapeEvacuation = Phase.Chargement;
            poigneePousser.Activer(false);
            TenirLeBord(false);
            ambulancierMarche.MarcheGuidee = false;
            ambulancierMarche.FaceTowards(portes);
            Dire(repliqueMonter);
            yield return Replier(avance);
            yield return new WaitForSeconds(1.2f); // Le temps de lire « Monte avec nous »

            // Le fondu au noir commence pendant que la civière glisse dedans : on ne la voit pas s'enfoncer dans l'ouverture
            EtapeEvacuation = Phase.Interieur;
            bool dedans = false;
            Vector3 regard = interieurCiviere.position - interieurJoueur.position;
            if (placerJoueur != null) placerJoueur.Aller(interieurJoueur.position, regard, () => { dedans = true; MonterALInterieur(); }, 0.6f);
            Vector3 seuil = civiere.position;
            float profondeur = demiLongueurCiviere * 2f + 0.6f;
            Son(0.5f);
            for (float t = 0f; t < 1.8f && !dedans; t += Time.deltaTime)
            {
                civiere.position = seuil + avance * (profondeur * Mathf.SmoothStep(0f, 1f, t / 1.8f));
                yield return null;
            }
            if (!dedans && placerJoueur == null)
            {
                dedans = true;
                MonterALInterieur();
            }
            yield return new WaitUntil(() => dedans);
            yield return new WaitForSeconds(1.2f);
            Dire(repliqueFin);
            yield return new WaitForSeconds(3.5f);
            Finir();
        }

        // Le bilan et la voix de fin
        private void Finir()
        {
            EtapeEvacuation = Phase.Terminee;
            if (bilan != null) bilan.Montrer();
            if (GuideVocal.Instance != null) GuideVocal.Instance.JouerBilan();
            deroulement = null;
        }

        // La civière sort de l'ambulance par l'arrière (pieds repliés), se pose au sol et déplie ses pieds
        private IEnumerator SortirCiviere()
        {
            Portes(out Vector3 portes, out Vector3 avance);
            Quaternion cap = Quaternion.LookRotation(avance, Vector3.up);
            Vector3 dedans = portes + avance * (demiLongueurCiviere - 0.2f) + Vector3.up * hauteurPlancher;
            Vector3 dehors = portes - avance * (demiLongueurCiviere + 0.35f);
            Plier(1f);
            civiere.SetPositionAndRotation(dedans, cap);
            Son(0.3f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                civiere.position = Vector3.Lerp(dedans, dehors + Vector3.up * hauteurPlancher, Mathf.SmoothStep(0f, 1f, t / 1.2f));
                yield return null;
            }
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
                civiere.position = dehors + Vector3.up * (hauteurPlancher * (1f - k));
                Plier(1f - k);
                yield return null;
            }
            civiere.position = dehors;
            Plier(0f);
        }

        // L'ambulancier pousse la civière (il marche derrière, les deux mains sur le cadre) jusqu'à côté de la victime ;
        // elle tourne pour se mettre parallèle
        private IEnumerator TirerCiviere(List<Vector3> trajet, Quaternion capFin)
        {
            ProceduralWalker marche = ambulancier.personnage;
            Quaternion capDepart = civiere.rotation;
            float total = Longueur(trajet);
            float parcouru = 0f;
            TenirLaCiviere(true);
            while (parcouru < total)
            {
                float reste = total - parcouru;
                float vitesse = Mathf.Max(0.25f, Mathf.Min(vitesseCiviere, reste * 1.5f, (parcouru + 0.3f) * 2f));
                parcouru = Mathf.Min(total, parcouru + vitesse * Time.deltaTime);
                Vector3 position = PointDuChemin(trajet, parcouru, out Vector3 direction);
                Quaternion cap = Quaternion.Slerp(capDepart, capFin, Mathf.SmoothStep(0f, 1f, parcouru / total));
                civiere.SetPositionAndRotation(position, cap);
                // Il marche derrière, tourné vers où il va
                marche.MarcheGuidee = true;
                marche.transform.SetPositionAndRotation(Derriere(position, cap, direction), Quaternion.LookRotation(direction, Vector3.up));
                AmbulancierTientLaCiviere = poseAmbulancier != null
                                            && poseAmbulancier.Poids(PoseIK.Membre.MainGauche) > 0.5f && poseAmbulancier.Poids(PoseIK.Membre.MainDroite) > 0.5f;
                if (AmbulancierTientLaCiviere) CiviereAmeneeEnLaTenant = true;
                yield return null;
            }
            marche.MarcheGuidee = false;
            civiere.rotation = capFin;
            TenirLaCiviere(false);
            Son(0.25f);
        }

        // Là où se tient celui qui pousse : derrière la civière, à 40 cm de son bord, dans le sens de la marche
        private Vector3 Derriere(Vector3 centre, Quaternion cap, Vector3 direction)
        {
            Vector3 local = Quaternion.Inverse(cap) * direction;
            float bord = Mathf.Abs(local.x) * largeurCiviere * 0.5f + Mathf.Abs(local.z) * demiLongueurCiviere;
            return Au(centre - direction * (bord + 0.4f), centre.y);
        }

        // Les mains de l'ambulancier sur le cadre de la civière, au plus près de lui (à 20 cm l'une de l'autre)
        private Vector3 PriseSurLaCiviere(bool gauche)
        {
            Transform corps = ambulancier.personnage.transform;
            Vector3 point = corps.position + corps.forward * 0.25f + corps.right * (gauche ? -0.2f : 0.2f);
            Vector3 local = civiere.InverseTransformPoint(point);
            local.x = Mathf.Clamp(local.x, -largeurCiviere * 0.5f, largeurCiviere * 0.5f);
            local.z = Mathf.Clamp(local.z, -demiLongueurCiviere, demiLongueurCiviere);
            local.y = hauteurMatelas - 0.04f;
            return civiere.TransformPoint(local);
        }

        // Coude vers l'extérieur et un peu vers le bas
        private Vector3 Coude(bool gauche)
        {
            Transform corps = ambulancier.personnage.transform;
            return corps.position + Vector3.up * 1.0f + corps.right * (gauche ? -0.45f : 0.45f) - corps.forward * 0.1f;
        }

        private void TenirLaCiviere(bool oui)
        {
            if (poseAmbulancier == null) return;
            if (oui)
            {
                poseAmbulancier.Viser(PoseIK.Membre.MainGauche, () => PriseSurLaCiviere(true), () => Coude(true));
                poseAmbulancier.Viser(PoseIK.Membre.MainDroite, () => PriseSurLaCiviere(false), () => Coude(false));
            }
            else
            {
                poseAmbulancier.Relacher(PoseIK.Membre.MainGauche);
                poseAmbulancier.Relacher(PoseIK.Membre.MainDroite);
                AmbulancierTientLaCiviere = false;
            }
        }

        // Il se penche (accroupi) et glisse ses mains sous les épaules de la victime : chaque main sous l'épaule de son côté
        private void PrendreLesEpaules()
        {
            if (poseAmbulancier == null) return;
            Animator animateur = victime.GetComponentInChildren<Animator>();
            Transform epauleG = animateur != null ? animateur.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
            Transform epauleD = animateur != null ? animateur.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            if (epauleG == null || epauleD == null) return;
            Transform corps = ambulancier.personnage.transform;
            bool gaucheAGauche = Vector3.Dot(epauleG.position - corps.position, corps.right) < 0f;
            Transform pourMainGauche = gaucheAGauche ? epauleG : epauleD, pourMainDroite = gaucheAGauche ? epauleD : epauleG;
            Vector3 SousLEpaule(Transform epaule) => epaule.position - Vector3.up * 0.05f - corps.forward * 0.04f;
            poseAmbulancier.abaissement = 0.62f; // Bien penché : un genou presque au sol, le dos incliné
            poseAmbulancier.inclinaison = 55f;
            poseAmbulancier.Accroupir(1f);
            poseAmbulancier.Viser(PoseIK.Membre.MainGauche, () => SousLEpaule(pourMainGauche), () => Coude(true));
            poseAmbulancier.Viser(PoseIK.Membre.MainDroite, () => SousLEpaule(pourMainDroite), () => Coude(false));
            AmbulancierPenche = true;
        }

        // À trois, on soulève, en plusieurs temps :
        // 0. la victime croise les bras et serre les jambes (l'ambulancier est déjà penché, mains sous les épaules) ;
        // 1. on la soulève de 30 cm, bien à plat ;
        // 2. on la porte en arc au-dessus de la civière (l'ambulancier fait un pas de côté avec elle, le joueur aussi) ;
        //    elle tourne un peu, et ses jambes suivent la hauteur de la main du joueur (± 12 cm) ;
        // 3. on la pose doucement, alignée : tête sur l'oreiller, pieds sur la civière. Puis les sangles se posent par-dessus.
        // La poignée des jambes reste dans la main du joueur (elle ne s'envole plus).
        private IEnumerator Soulever(Corps corps)
        {
            victimeAuSol = new Pose(victime.position, victime.rotation);
            victimeDeplacee = true;
            Transform poignee = poigneeJambes.transform;
            if (poigneeJambes.lueur != null) poigneeJambes.lueur.gameObject.SetActive(false); // Elle est dans la main : plus besoin de briller

            // Où poser le corps : le haut de la tête près de l'oreiller (+Z de la civière = côté tête), au milieu de la largeur
            Vector3 hautTete = corps.tete + corps.axe * 0.12f, boutPieds = corps.pieds - corps.axe * 0.06f;
            float longueurCorps = Vector3.Distance(hautTete, boutPieds);
            float versOreiller = Mathf.Max(0f, (2f * demiLongueurCiviere - longueurCorps) * 0.5f - 0.06f);
            Vector3 milieuCorps = (hautTete + boutPieds) * 0.5f;
            Vector3 avantCiviere = Vector3.ProjectOnPlane(civiere.forward, Vector3.up).normalized;
            Vector3 milieuCiviere = Au(civiere.position + avantCiviere * versOreiller, corps.sol);
            Vector3 plat = Vector3.ProjectOnPlane(milieuCiviere - milieuCorps, Vector3.up);
            float montee = civiere.position.y + hauteurMatelas - corps.sol;

            Pose depart = new Pose(victime.position, victime.rotation);
            Vector3 pivotDepart = Au(corps.tete - corps.axe * 0.25f, corps.sol); // Les épaules : l'ambulancier tient là
            float bras = Mathf.Max(0.5f, Vector3.Distance(Au(corps.jambes, 0f), Au(pivotDepart, 0f)));
            float signe = (Quaternion.AngleAxis(1f, corps.cote) * -corps.axe).y >= 0f ? 1f : -1f; // + = jambes plus haut

            ProceduralWalker marche = ambulancier.personnage;
            Vector3 ambulancierDepart = marche.transform.position;
            Vector3 mainDepart = poigneeJambes.Tenue ? poigneeJambes.PointTenu : poignee.position;
            // Le joueur fait le pas de côté avec la victime, sauf s'il est déjà du côté de la civière (il y entrerait)
            bool joueurSuit = origine != null && origine.Camera != null && plat.sqrMagnitude > 0.0001f
                              && Vector3.Dot(Au(origine.Camera.transform.position, 0f) - Au(corps.centre, 0f), plat.normalized) < 0.3f;
            if (poseVictime != null)
            {
                poseVictime.CroiserLesBras(true);
                poseVictime.SerrerLesJambes(true);
            }
            if (poseAmbulancier != null) poseAmbulancier.Accroupir(1f);

            const float preparer = 0.6f, lever = 0.9f, porter = 1.4f, poser = 0.9f;
            const float total = preparer + lever + porter + poser;
            float levee = 0f;
            Vector3 platAvant = Vector3.zero;
            EcartPoigneeMain = 0f;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float k1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - preparer) / lever));
                float k2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - preparer - lever) / porter));
                float k3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - preparer - lever - porter) / poser));
                float y = Mathf.Lerp(0.3f * k1, montee + 0.12f, k2) + Mathf.Sin(Mathf.PI * k2) * 0.08f;
                y = Mathf.Lerp(y, montee, k3);
                Vector3 platCourant = plat * k2;
                Vector3 d = platCourant + Vector3.up * y;

                // Les jambes suivent la hauteur de la main (± 12 cm), puis se remettent à plat pour la pose
                bool tenue = poigneeJambes.Tenue;
                float voulue = tenue ? Mathf.Clamp(poigneeJambes.PointTenu.y - (mainDepart.y + y), -0.12f, 0.12f) * (1f - k3) : 0f;
                levee = Mathf.Lerp(levee, voulue, 1f - Mathf.Exp(-6f * Time.deltaTime));
                float angleLever = Mathf.Asin(Mathf.Clamp(levee / bras, -0.3f, 0.3f)) * Mathf.Rad2Deg + 3f * k1 * (1f - k3);
                float angleRouler = 5f * Mathf.Sin(Mathf.PI * k2);
                Quaternion penche = Quaternion.AngleAxis(angleRouler, corps.axe) * Quaternion.AngleAxis(signe * angleLever, corps.cote);
                Vector3 pivot = pivotDepart + d;
                victime.SetPositionAndRotation(pivot + penche * (depart.position + d - pivot), penche * depart.rotation);

                // L'ambulancier se redresse un peu pour porter, fait un pas de côté, se penche de nouveau pour poser
                marche.transform.position = ambulancierDepart + platCourant;
                if (poseAmbulancier != null) poseAmbulancier.Accroupir(Mathf.Lerp(Mathf.Lerp(1f, 0.45f, k1), 0.85f, k3));

                // Le joueur fait le pas de côté avec elle (il tient ses jambes)
                Vector3 pas = platCourant - platAvant;
                platAvant = platCourant;
                if (joueurSuit && tenue && pas.sqrMagnitude > 0f)
                {
                    origine.transform.position += pas;
                    Physics.SyncTransforms();
                }

                // La poignée reste dans la main ; sans main, elle suit les jambes
                Vector3 jambes = pivot + penche * (corps.jambes + d - pivot) + Vector3.up * 0.04f;
                poignee.position = tenue ? poigneeJambes.PointTenu : jambes;
                if (tenue) EcartPoigneeMain = Mathf.Max(EcartPoigneeMain, Vector3.Distance(poignee.position, poigneeJambes.PointTenu));
                yield return null;
            }
            victime.SetPositionAndRotation(depart.position + plat + Vector3.up * montee, depart.rotation);
            victime.SetParent(ancre, true);
            PatientSurLaCiviere = true;
            poigneeJambes.Activer(false);
            if (poseAmbulancier != null) poseAmbulancier.ToutRelacher();
            AmbulancierPenche = false;
            yield return Attacher();
        }

        // Les sangles se posent par-dessus le corps (poitrine et cuisses), en 0,3 s, comme tirées d'un bord à l'autre
        private IEnumerator Attacher()
        {
            if (sangles == null) yield break;
            PlacerSangles();
            sangles.SetActive(true);
            Son(0.6f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                DeroulerSangles(Mathf.SmoothStep(0.05f, 1f, t / 0.3f));
                yield return null;
            }
            DeroulerSangles(1f);
            yield return new WaitForSeconds(0.25f);
            Son(0.6f);
        }

        private void DeroulerSangles(float k)
        {
            if (taillesSangles == null) return;
            for (int i = 0; i < sangles.transform.childCount && i < taillesSangles.Length; i++)
            {
                Transform sangle = sangles.transform.GetChild(i);
                sangle.localScale = new Vector3(taillesSangles[i].x * k, taillesSangles[i].y, taillesSangles[i].z);
            }
        }

        // Chaque sangle passe au-dessus du corps à sa hauteur réelle : la 1re sur la poitrine, la 2e sur les cuisses.
        // Les côtés de la sangle descendent jusqu'au matelas (elle entoure le corps, sans le traverser)
        private void PlacerSangles()
        {
            Animator animateur = victime.GetComponentInChildren<Animator>();
            if (animateur == null || !animateur.isHuman || sangles.transform.childCount == 0) return;
            Transform poitrine = animateur.GetBoneTransform(HumanBodyBones.UpperChest);
            if (poitrine == null) poitrine = animateur.GetBoneTransform(HumanBodyBones.Chest);
            Transform cuisseG = animateur.GetBoneTransform(HumanBodyBones.LeftUpperLeg), genouG = animateur.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform cuisseD = animateur.GetBoneTransform(HumanBodyBones.RightUpperLeg), genouD = animateur.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (poitrine == null || cuisseG == null || genouG == null || cuisseD == null || genouD == null) return;
            Vector3 cuisses = (Vector3.Lerp(cuisseG.position, genouG.position, 0.5f) + Vector3.Lerp(cuisseD.position, genouD.position, 0.5f)) * 0.5f;
            var places = new[] { (poitrine.position, 0.15f), (cuisses, 0.1f) };
            Transform parent = sangles.transform;
            float matelas = parent.InverseTransformPoint(civiere.TransformPoint(new Vector3(0f, hauteurMatelas, 0f))).y;
            for (int i = 0; i < parent.childCount && i < places.Length; i++)
            {
                Transform sangle = parent.GetChild(i);
                Vector3 local = parent.InverseTransformPoint(places[i].Item1 + Vector3.up * places[i].Item2);
                float dessus = Mathf.Max(local.y, matelas + 0.08f);
                sangle.localPosition = new Vector3(0f, dessus, local.z);
                float hauteur = dessus - matelas;
                foreach (Transform morceau in sangle)
                {
                    if (!morceau.name.StartsWith("Cote")) continue;
                    morceau.localPosition = new Vector3(morceau.localPosition.x, -hauteur * 0.5f, 0f);
                    morceau.localScale = new Vector3(morceau.localScale.x, hauteur, morceau.localScale.z);
                }
            }
        }

        /// <summary>
        /// Chaque sangle est-elle au-dessus du corps (pas dedans) ? Compare sa hauteur à celle de la poitrine et des cuisses.
        /// </summary>
        public bool SanglesAuDessusDuCorps(out string detail)
        {
            detail = "sangles introuvables";
            if (sangles == null || !sangles.activeInHierarchy || sangles.transform.childCount < 2) return false;
            Animator animateur = victime.GetComponentInChildren<Animator>();
            Transform poitrine = animateur != null ? animateur.GetBoneTransform(HumanBodyBones.UpperChest) : null;
            if (poitrine == null && animateur != null) poitrine = animateur.GetBoneTransform(HumanBodyBones.Chest);
            Transform cuisse = animateur != null ? animateur.GetBoneTransform(HumanBodyBones.LeftUpperLeg) : null;
            Transform genou = animateur != null ? animateur.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
            if (poitrine == null || cuisse == null || genou == null) return false;
            float ecartPoitrine = sangles.transform.GetChild(0).position.y - poitrine.position.y;
            float ecartCuisses = sangles.transform.GetChild(1).position.y - Vector3.Lerp(cuisse.position, genou.position, 0.5f).y;
            detail = $"sangle poitrine {ecartPoitrine * 100f:0} cm au-dessus de l'os, sangle cuisses {ecartCuisses * 100f:0} cm";
            return ecartPoitrine > 0.08f && ecartCuisses > 0.05f;
        }

        // Le joueur tient la poignée : la civière roule vers l'ambulance et il avance avec elle (il la lâche : elle s'arrête)
        private IEnumerator Pousser(List<Vector3> rail, Quaternion capFin)
        {
            Quaternion capDepart = civiere.rotation;
            float total = Longueur(rail);
            float parcouru = 0f, vitesse = 0f;
            bool derriere = false;
            while (parcouru < total)
            {
                bool tenue = poigneePousser.Tenue;
                // La première fois : s'il est loin, le joueur se retrouve derrière la civière (fondu)
                if (tenue && !derriere)
                {
                    derriere = true;
                    PlacerDerriereLaCiviere();
                }
                bool pousse = tenue && (placerJoueur == null || !placerJoueur.EnDeplacement);
                vitesse = Mathf.MoveTowards(vitesse, pousse ? vitessePousser : 0f, 1.6f * Time.deltaTime);
                Vector3 avantPoignee = poigneePousser.transform.position;
                parcouru = Mathf.Min(total, parcouru + vitesse * Time.deltaTime);
                if (Progression < 0.5f && parcouru / total >= 0.5f) Dire(repliqueRoute, 3f);
                Progression = parcouru / total;
                Vector3 position = PointDuChemin(rail, parcouru, out Vector3 direction);
                civiere.SetPositionAndRotation(position, Quaternion.Slerp(capDepart, capFin, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Progression / 0.75f))));
                if (pousse && origine != null && vitesse > 0f)
                {
                    origine.transform.position += poigneePousser.transform.position - avantPoignee; // Il avance avec elle
                    Physics.SyncTransforms();
                }
                Accompagner(direction, vitesse > 0.05f);
                yield return null;
            }
            Progression = 1f;
        }

        private void PlacerDerriereLaCiviere()
        {
            if (placerJoueur == null || origine == null || origine.Camera == null) return;
            Vector3 place = poigneePousser.transform.position - civiere.forward * 0.45f;
            Vector3 tete = origine.Camera.transform.position;
            if (Vector3.Distance(new Vector3(tete.x, 0f, tete.z), new Vector3(place.x, 0f, place.z)) < 0.9f) return;
            placerJoueur.Aller(Au(place, civiere.position.y), civiere.forward);
        }

        // L'ambulancier marche à côté de la civière, vers la tête (assez près pour y garder une main)
        private Vector3 PlaceAccompagnateur() => Au(civiere.position + civiere.rotation * new Vector3(0.62f, 0f, 0.25f), civiere.position.y);

        // Une main sur le bord de la civière (celle de son côté), l'autre le long du corps
        private void TenirLeBord(bool oui)
        {
            if (poseAmbulancier == null) return;
            if (!oui)
            {
                poseAmbulancier.Relacher(PoseIK.Membre.MainGauche);
                poseAmbulancier.Relacher(PoseIK.Membre.MainDroite);
                return;
            }
            Transform corps = ambulancier.personnage.transform;
            bool gauche = Vector3.Dot(civiere.position - corps.position, corps.right) < 0f;
            Vector3 Bord()
            {
                Vector3 local = civiere.InverseTransformPoint(corps.position);
                float cote = Mathf.Sign(local.x) * largeurCiviere * 0.5f;
                return civiere.TransformPoint(new Vector3(cote, hauteurMatelas - 0.04f, Mathf.Clamp(local.z + 0.1f, -demiLongueurCiviere + 0.1f, demiLongueurCiviere - 0.1f)));
            }
            poseAmbulancier.Viser(gauche ? PoseIK.Membre.MainGauche : PoseIK.Membre.MainDroite, Bord, () => Coude(gauche));
            poseAmbulancier.Relacher(gauche ? PoseIK.Membre.MainDroite : PoseIK.Membre.MainGauche);
        }

        private void Accompagner(Vector3 direction, bool enMarche)
        {
            ProceduralWalker marche = ambulancier.personnage;
            if (marche.IsWalking) return; // Il n'est pas encore arrivé à côté de la civière
            marche.MarcheGuidee = enMarche;
            Vector3 place = PlaceAccompagnateur();
            marche.transform.position = place;
            Vector3 regard = enMarche ? direction : civiere.position - place;
            regard = Vector3.ProjectOnPlane(regard, Vector3.up);
            if (regard.sqrMagnitude > 0.0001f)
                marche.transform.rotation = Quaternion.RotateTowards(marche.transform.rotation, Quaternion.LookRotation(regard, Vector3.up), 180f * Time.deltaTime);
        }

        // Les pieds se replient, la civière monte au niveau du plancher, au bord des portes (elle glisse dedans pendant le fondu)
        private IEnumerator Replier(Vector3 avance)
        {
            Vector3 a = civiere.position;
            Son(0.5f);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                civiere.position = a + avance * (0.3f * k) + Vector3.up * (hauteurPlancher * k);
                Plier(k);
                yield return null;
            }
            Plier(1f);
            civiere.position = a + avance * 0.3f + Vector3.up * hauteurPlancher;
        }

        // Pendant le fondu au noir : l'intérieur apparaît, la civière (avec la victime) et l'ambulancier y sont ;
        // le joueur est assis sur le banc (vue à hauteur d'une personne assise)
        private void MonterALInterieur()
        {
            interieur.SetActive(true);
            ArreterAmbiance();
            KneelHeightAdjuster hauteur = FindAnyObjectByType<KneelHeightAdjuster>();
            if (hauteur != null) hauteur.Asseoir();
            Plier(0f);
            civiere.SetPositionAndRotation(interieurCiviere.position, interieurCiviere.rotation);
            ProceduralWalker marche = ambulancier.personnage;
            Transform place = interieurAmbulancier != null ? interieurAmbulancier : interieurJoueur;
            marche.PlaceAt(place.position, place.rotation);
            if (ambulancier.bulle != null) ambulancier.bulle.Masquer();

            if (sonRoute != null)
            {
                sonRoute.clip = SonsSynthetiques.Moteur;
                sonRoute.loop = true;
                sonRoute.Play();
            }
            if (sireneInterieur != null)
            {
                sireneInterieur.clip = SonsSynthetiques.Sirene;
                sireneInterieur.loop = true;
                sireneInterieur.Play();
            }
            if (moniteur != null) battements = StartCoroutine(Battements());
        }

        // Le moniteur bipe à chaque battement de cœur (72 par minute)
        private IEnumerator Battements()
        {
            var attente = new WaitForSeconds(60f / 72f);
            while (true)
            {
                moniteur.PlayOneShot(SonsSynthetiques.BipAigu, 0.35f);
                yield return attente;
            }
        }

        // --- Remise à zéro ---

        private void Reinitialiser(bool remettreAuSol)
        {
            StopAllCoroutines();
            deroulement = battements = null;
            EtapeEvacuation = Phase.Aucune;
            Progression = 0f;
            AmbulancierPenche = AmbulancierTientLaCiviere = false;
            if (poigneeJambes != null) poigneeJambes.Activer(false);
            if (poigneePousser != null) poigneePousser.Activer(false);
            if (poseVictime != null) poseVictime.ToutRelacher(true);
            if (poseAmbulancier != null) poseAmbulancier.ToutRelacher(true);
            ArreterAmbiance();
            DeroulerSangles(1f);

            // La victime est détachée de la civière (avant de la cacher : elle y est attachée) et revient par terre
            if (victimeDeplacee && victime != null)
            {
                victime.SetParent(parentVictime, true);
                if (remettreAuSol) victime.SetPositionAndRotation(victimeAuSol.position, victimeAuSol.rotation);
            }
            victimeDeplacee = false;
            PatientSurLaCiviere = false;
            if (sangles != null) sangles.SetActive(false);

            Plier(0f);
            if (civiere != null)
            {
                civiere.SetPositionAndRotation(civiereRangee.position, civiereRangee.rotation);
                civiere.gameObject.SetActive(false);
            }
            if (interieur != null) interieur.SetActive(false);
            foreach (AudioSource son in new[] { sonRoute, sireneInterieur, moniteur, sonCiviere })
                if (son != null) son.Stop();
            if (ambulancier != null && ambulancier.personnage != null) ambulancier.personnage.MarcheGuidee = false;
        }

        // --- Outils ---

        private void Dire(string replique, float secondes = 0f)
        {
            if (ambulancier != null && ambulancier.bulle != null) ambulancier.bulle.Dire(replique, secondes);
        }

        private void Son(float volume)
        {
            if (sonCiviere != null) sonCiviere.PlayOneShot(SonsSynthetiques.Bip, volume);
        }

        /// <summary>Le bruit de la ville et le moteur de l'ambulance au ralenti s'entendent pendant toute la fin.</summary>
        public bool AmbianceEnCours => sonVille != null && sonVille.isPlaying;

        // Bruit de la ville (partout, doux) et moteur de l'ambulance garée au ralenti (vient de l'ambulance) :
        // la fin n'est plus silencieuse en attendant le cœur, la civière et le chargement
        private void DemarrerAmbiance()
        {
            if (volumeVille <= 0f) return;
            if (sonVille == null)
            {
                sonVille = gameObject.AddComponent<AudioSource>();
                sonVille.playOnAwake = false;
                sonVille.spatialBlend = 0f;
                sonVille.loop = true;
            }
            sonVille.clip = SonsSynthetiques.Ville;
            sonVille.volume = volumeVille;
            if (!sonVille.isPlaying) sonVille.Play();

            if (ambulancier == null || ambulancier.ambulance == null) return;
            if (moteurDehors == null)
            {
                moteurDehors = ambulancier.ambulance.AddComponent<AudioSource>();
                moteurDehors.playOnAwake = false;
                moteurDehors.spatialBlend = 1f;
                moteurDehors.rolloffMode = AudioRolloffMode.Linear;
                moteurDehors.minDistance = 2f;
                moteurDehors.maxDistance = 30f;
                moteurDehors.loop = true;
            }
            moteurDehors.clip = SonsSynthetiques.Moteur;
            moteurDehors.pitch = 0.55f;
            moteurDehors.volume = 0.3f;
            if (!moteurDehors.isPlaying) moteurDehors.Play();
        }

        private void ArreterAmbiance()
        {
            if (sonVille != null) sonVille.Stop();
            if (moteurDehors != null) moteurDehors.Stop();
        }

        // 0 = pieds dépliés (au sol), 1 = repliés sous le cadre
        private void Plier(float k)
        {
            if (pieds == null) return;
            pieds.localScale = new Vector3(taillePieds.x, taillePieds.y * Mathf.Lerp(1f, 0.3f, k), taillePieds.z);
            pieds.localPosition = placePieds;
        }

        private static Vector3 Au(Vector3 point, float sol) => new Vector3(point.x, sol, point.z);

        // Les portes arrière de l'ambulance garée (au sol) et la direction de l'ambulance (son avant)
        private void Portes(out Vector3 portes, out Vector3 avance)
        {
            Transform ambulance = ambulancier.ambulance.transform;
            var caisse = ambulance.GetComponent<BoxCollider>();
            float arriere = caisse != null ? caisse.center.z - caisse.size.z * 0.5f : -2.2f;
            portes = Au(ambulance.TransformPoint(new Vector3(0f, 0f, arriere)), ambulance.position.y);
            avance = Vector3.ProjectOnPlane(ambulance.forward, Vector3.up).normalized;
        }

        // Où est la victime couchée, d'après son squelette
        private bool Mesurer(out Corps corps)
        {
            corps = default;
            Animator animateur = victime.GetComponentInChildren<Animator>();
            if (animateur == null || !animateur.isHuman) return false;
            Transform tete = animateur.GetBoneTransform(HumanBodyBones.Head);
            Transform piedG = animateur.GetBoneTransform(HumanBodyBones.LeftFoot), piedD = animateur.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform genouG = animateur.GetBoneTransform(HumanBodyBones.LeftLowerLeg), genouD = animateur.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (tete == null || piedG == null || piedD == null) return false;

            corps.sol = ambulancier.pointArrivee.position.y; // Le sol à côté de la victime (là où l'ambulancier s'agenouille)
            corps.tete = Au(tete.position, corps.sol);
            corps.pieds = Au((piedG.position + piedD.position) * 0.5f, corps.sol);
            corps.axe = Vector3.ProjectOnPlane(corps.tete - corps.pieds, Vector3.up);
            if (corps.axe.sqrMagnitude < 0.01f) return false;
            corps.axe.Normalize();
            corps.cote = Vector3.Cross(Vector3.up, corps.axe);
            corps.centre = (corps.tete + corps.pieds) * 0.5f;
            Vector3 genoux = genouG != null && genouD != null ? (genouG.position + genouD.position) * 0.5f : (piedG.position + piedD.position) * 0.5f;
            corps.jambes = Vector3.Lerp(genoux, (piedG.position + piedD.position) * 0.5f, 0.45f); // Les tibias
            return true;
        }

        private IEnumerator Marcher(List<Vector3> points, float vitesse)
        {
            ProceduralWalker marche = ambulancier.personnage;
            marche.MarcheGuidee = false;
            if (points == null || points.Count == 0) yield break;
            bool arrive = false;
            marche.WalkTo(points, () => arrive = true, vitesse);
            float limite = Time.time + 20f;
            while (!arrive && Time.time < limite) yield return null;
            if (!arrive) marche.PlaceAt(points[points.Count - 1], marche.transform.rotation); // Coincé : il y est quand même
        }

        // Le chemin de a à b sans passer sur la victime : tout droit si possible, sinon par un ou deux coins autour d'elle.
        // margeLong : marge aux pieds et à la tête ; margeCote : marge sur les côtés. Renvoie les points après a (b compris).
        private static List<Vector3> Contourner(Vector3 a, Vector3 b, Corps corps, float margeLong, float margeCote)
        {
            Vector2 Local(Vector3 p) => new Vector2(Vector3.Dot(p - corps.centre, corps.axe), Vector3.Dot(p - corps.centre, corps.cote));
            Vector3 Monde(Vector2 p, float y) => Au(corps.centre + corps.axe * p.x + corps.cote * p.y, y);

            float demi = Vector3.Distance(corps.tete, corps.pieds) * 0.5f;
            var zone = Rect.MinMaxRect(-demi - margeLong, -0.45f - margeCote, demi + margeLong, 0.45f + margeCote);
            var dedans = Rect.MinMaxRect(zone.xMin + 0.01f, zone.yMin + 0.01f, zone.xMax - 0.01f, zone.yMax - 0.01f);
            Vector2 la = Local(a), lb = Local(b);
            var chemin = new List<Vector3>();
            if (!Traverse(la, lb, dedans))
            {
                chemin.Add(b);
                return chemin;
            }

            Vector2[] coins = { new Vector2(zone.xMin, zone.yMin), new Vector2(zone.xMin, zone.yMax), new Vector2(zone.xMax, zone.yMax), new Vector2(zone.xMax, zone.yMin) };
            float meilleur = float.MaxValue;
            Vector2[] retenu = null;
            for (int i = 0; i < 4; i++)
            {
                if (!Traverse(la, coins[i], dedans) && !Traverse(coins[i], lb, dedans))
                {
                    float l = Vector2.Distance(la, coins[i]) + Vector2.Distance(coins[i], lb);
                    if (l < meilleur) { meilleur = l; retenu = new[] { coins[i] }; }
                }
                foreach (int j in new[] { (i + 1) % 4, (i + 3) % 4 })
                {
                    if (Traverse(la, coins[i], dedans) || Traverse(coins[i], coins[j], dedans) || Traverse(coins[j], lb, dedans)) continue;
                    float l = Vector2.Distance(la, coins[i]) + Vector2.Distance(coins[i], coins[j]) + Vector2.Distance(coins[j], lb);
                    if (l < meilleur) { meilleur = l; retenu = new[] { coins[i], coins[j] }; }
                }
            }
            if (retenu != null)
                foreach (Vector2 coin in retenu) chemin.Add(Monde(coin, a.y));
            chemin.Add(b);
            return chemin;
        }

        // Le segment p → q passe-t-il dans le rectangle ? (découpage de Liang-Barsky)
        private static bool Traverse(Vector2 p, Vector2 q, Rect r)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = q - p;
            float[] pp = { -d.x, d.x, -d.y, d.y };
            float[] qq = { p.x - r.xMin, r.xMax - p.x, p.y - r.yMin, r.yMax - p.y };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Abs(pp[i]) < 1e-6f)
                {
                    if (qq[i] < 0f) return false;
                    continue;
                }
                float t = qq[i] / pp[i];
                if (pp[i] < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            return t1 - t0 > 1e-4f;
        }

        private static float Longueur(List<Vector3> chemin)
        {
            float total = 0f;
            for (int i = 1; i < chemin.Count; i++) total += Vector3.Distance(chemin[i - 1], chemin[i]);
            return Mathf.Max(total, 0.001f);
        }

        // Le point du chemin à « distance » du départ, et la direction du chemin à cet endroit
        private static Vector3 PointDuChemin(List<Vector3> chemin, float distance, out Vector3 direction)
        {
            direction = Vector3.forward;
            for (int i = 1; i < chemin.Count; i++)
            {
                Vector3 segment = chemin[i] - chemin[i - 1];
                float longueur = segment.magnitude;
                if (longueur < 1e-4f) continue;
                direction = Vector3.ProjectOnPlane(segment, Vector3.up).normalized;
                if (distance <= longueur || i == chemin.Count - 1)
                    return chemin[i - 1] + segment * Mathf.Clamp01(distance / longueur);
                distance -= longueur;
            }
            return chemin[chemin.Count - 1];
        }
    }
}
