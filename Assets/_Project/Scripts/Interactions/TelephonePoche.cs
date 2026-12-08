using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Le téléphone du joueur est dans sa poche de poitrine (à droite, juste sous le menton) et le suit partout :
    /// quand il marche, se téléporte, tourne ou s'agenouille. Il est tourné vers ses yeux : on le voit en baissant le regard.
    /// Pour appeler le 911, on le sort de sa poche avec le bouton de prise (grip) : TelephoneAppel lance l'appel.
    /// Dans la main, on le tient comme un vrai téléphone, l'écran tourné vers soi. Lâché, il retourne dans la poche.
    /// Le corps ne tourne pas à chaque coup d'œil : la poche ne bouge pas quand on baisse la tête pour la regarder.
    /// Touche de test dans Unity : F9 = sortir le téléphone et appeler le 911.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class TelephonePoche : MonoBehaviour
    {
        [Tooltip("Caméra du joueur (sa tête).")]
        public Transform tete;
        [Tooltip("XR Origin : le sol du joueur (il bouge avec la téléportation et la rotation).")]
        public Transform origine;

        [Header("Place de la poche")]
        [Tooltip("1 = poche droite, -1 = poche gauche.")]
        public float cote = 1f;
        [Tooltip("Écart sur le côté depuis le milieu du corps (en mètres).")]
        public float ecartCote = 0.12f;
        [Tooltip("Décalage vers l'avant, depuis les yeux (en mètres) : devant la poitrine.")]
        public float versAvant = 0.14f;
        [Tooltip("Distance sous les yeux (en mètres) : 0,32 = poche de poitrine, debout comme à genoux.")]
        public float sousLesYeux = 0.32f;
        [Tooltip("Coché : on retourne le téléphone (si on voit son dos au lieu de son écran).")]
        public bool retourner;

        [Header("Corps")]
        [Tooltip("De combien la tête peut tourner sans que le corps suive (en degrés).")]
        public float rotationTeteLibre = 40f;
        [Tooltip("Vitesse à laquelle le corps se remet face à la tête.")]
        public float recentrage = 0.5f;

        [Header("Stabilité")]
        [Tooltip("Lissage dans la poche (en secondes) : le suivi de la tête tremble un peu.")]
        [Range(0f, 0.3f)]
        public float lissagePoche = 0.1f;
        [Tooltip("Lissage dans la vraie main (en secondes) : le suivi des doigts tremble un peu.")]
        [Range(0f, 0.2f)]
        public float lissageMain = 0.05f;

        // Des yeux au pivot du cou (repère de la tête) : la tête tourne autour du cou, pas autour des yeux
        private static readonly Vector3 CouVersYeux = new Vector3(0f, 0.075f, 0.08f);

        /// <summary>Le centre du téléphone (son point d'origine peut être au bout du modèle).</summary>
        public Vector3 Centre
        {
            get { Initialiser(); return transform.TransformPoint(centreLocal); }
        }

        /// <summary>Vrai quand le téléphone est rangé dans la poche (ni tenu, ni en train d'y retourner).</summary>
        public bool DansLaPoche => grab != null && !grab.isSelected && !retour && !tenuALaMain;

        /// <summary>Vrai quand une vraie main (manettes posées) tient le téléphone en le pinçant.</summary>
        public bool TenuALaMain => tenuALaMain;

        /// <summary>Vrai quand le téléphone est dans une main : manette (bouton de prise) ou vraie main.</summary>
        public bool EnMain => (grab != null && grab.isSelected) || tenuALaMain;

        private XRGrabInteractable grab;
        private Transform repere, bulle;        // Repère bleu du mode Guidé, sous-titres du 911
        private bool accessoiresCherches;
        private bool bulleSuitLaTete;           // Les sous-titres suivent déjà doucement le regard
        private Vector3 centreLocal;            // Centre du modèle, dans le repère du téléphone
        private Vector3 axeLongueur = Vector3.up, axeFace = Vector3.forward; // Idem : haut du téléphone, côté écran
        private bool formeConnue;
        private float demiLongueur = 0.08f;     // En mètres
        private float largeurEcran = 0.06f;     // En mètres
        private Vector3 centreEcranLocal;       // Juste devant l'écran, dans le repère du téléphone
        private TMPro.TextMeshPro ecran;        // Ce qu'affiche l'écran : l'heure, ou l'appel en cours
        private TelephoneAppel appel;
        private float debutAppel = -1f;
        private Quaternion rotationScene;       // Orientation dans la scène (si la forme est inconnue)
        private bool initialise;
        private float lacetCorps; // Direction du corps, par rapport à l'XR Origin (en degrés)
        private bool lacetConnu;
        private bool retour;
        private bool tenuALaMain;
        private bool placeConnue;
        private Renderer[] rendusRepere;

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            appel = GetComponent<TelephoneAppel>();
            Initialiser();
            CreerPointDePrise();
            AllumerEcran();
            if (tete == null && Camera.main != null) tete = Camera.main.transform;
            if (origine == null)
            {
                var xrOrigine = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (xrOrigine != null) origine = xrOrigine.transform;
            }
        }

        private void OnEnable()
        {
            grab.selectEntered.AddListener(OnPris);
            grab.selectExited.AddListener(OnLache);
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnPris);
            grab.selectExited.RemoveListener(OnLache);
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnPris(SelectEnterEventArgs args) => retour = false;
        private void OnLache(SelectExitEventArgs args) => retour = true;

        private void Start()
        {
            ScenarioManager scenario = ScenarioManager.Instance;
            Montrer(scenario != null && scenario.CurrentStep == ScenarioStepId.CallForHelp);
        }

        // Le téléphone ne sert qu'à l'étape Alerter : il y apparaît dans la poche. Le reste du temps, il est rangé et caché
        // (sinon, en baissant la tête vers la victime pour masser ou poser les électrodes, on l'aurait juste devant les yeux).
        // À la fin de l'appel, la main le lâche : il faut les deux mains pour la RCR.
        private void OnStepChanged(ScenarioStepId step)
        {
            Ranger();
            Montrer(step == ScenarioStepId.CallForHelp);
        }

        /// <summary>Vrai quand le téléphone est visible et qu'on peut le prendre (étape Alerter).</summary>
        public bool Visible { get; private set; } = true;

        /// <summary>La montre sert de téléphone : celui de la poche reste toujours caché (il garde le haut-parleur du 911).</summary>
        public bool RemplaceParLaMontre { get; private set; }

        /// <summary>Appelé par la montre connectée : on appelle le 911 depuis le poignet, plus d'objet à sortir ou à échapper.</summary>
        public void RemplacerParLaMontre()
        {
            RemplaceParLaMontre = true;
            Montrer(false);
        }

        private void Montrer(bool visible)
        {
            if (RemplaceParLaMontre) visible = false;
            Visible = visible;
            foreach (Renderer rendu in GetComponentsInChildren<Renderer>(true))
            {
                if (!SousUnAccessoireExterieur(rendu.transform)) rendu.enabled = visible; // Le repère et les sous-titres gèrent leur affichage
            }
            foreach (Collider forme in GetComponentsInChildren<Collider>(true))
            {
                if (!SousUnAccessoireExterieur(forme.transform)) forme.enabled = visible; // Caché : rien ne peut le toucher ni le viser
            }
            if (grab != null) grab.enabled = visible;
        }

        private bool SousUnAccessoireExterieur(Transform t)
        {
            for (Transform p = t; p != null && p != transform; p = p.parent)
            {
                if (p.name == "Repere" || p.name == "BulleTelephone") return true;
            }
            return false;
        }

        private void Update()
        {
            // Test sans casque : F9 = sortir le téléphone de sa poche et appeler
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame && appel != null)
                appel.Decrocher();

            // L'écran : l'appel en cours et sa durée, sinon l'heure
            if (ecran == null) return;
            bool enAppel = appel != null && appel.AppelEnCours;
            if (enAppel && debutAppel < 0f) debutAppel = Time.time;
            if (!enAppel) debutAppel = -1f;
            if (enAppel)
            {
                int secondes = Mathf.FloorToInt(Time.time - debutAppel);
                ecran.text = $"<size=60%>Appel en cours</size>\n<b><nobr>9-1-1</nobr></b>\n<size=60%>{secondes / 60}:{secondes % 60:00}</size>";
            }
            else
            {
                ecran.text = $"<b>{System.DateTime.Now:HH:mm}</b>\n<size=50%>Urgence : <nobr>9-1-1</nobr></size>";
            }
        }

        /// <summary>
        /// Allume l'écran du téléphone : un texte posé juste devant la plaque de l'écran.
        /// Publique pour l'outil de contrôle (photo du téléphone sans lancer le jeu).
        /// </summary>
        public void AllumerEcran()
        {
            Initialiser();
            if (ecran != null || !formeConnue) return;
            var objet = new GameObject("EcranTexte");
            if (!Application.isPlaying) objet.hideFlags = HideFlags.HideAndDontSave; // Photo de contrôle : rien dans la scène
            objet.transform.SetParent(transform, false);
            objet.transform.localPosition = centreEcranLocal;
            // Un texte se lit en regardant dans le sens de son axe Z : il regarde donc vers l'intérieur du téléphone
            objet.transform.localRotation = Quaternion.LookRotation(-axeFace, axeLongueur);
            float echelle = Mathf.Max(transform.lossyScale.x, 1e-4f);
            objet.transform.localScale = Vector3.one / echelle; // Tailles en mètres
            ecran = objet.AddComponent<TMPro.TextMeshPro>();
            ecran.rectTransform.sizeDelta = new Vector2(largeurEcran * 0.85f, demiLongueur * 1.2f);
            ecran.alignment = TMPro.TextAlignmentOptions.Center;
            ecran.enableAutoSizing = true;
            ecran.fontSizeMin = 0.01f;
            ecran.fontSizeMax = 0.25f;
            ecran.color = new Color(0.85f, 0.95f, 1f);
            ecran.text = $"<b>{System.DateTime.Now:HH:mm}</b>\n<size=50%>Urgence : <nobr>9-1-1</nobr></size>";
            ecran.ForceMeshUpdate();
        }

        private void LateUpdate()
        {
            if (tete == null) return;
            if (!grab.isSelected && !tenuALaMain) // Tenu en main : c'est la main qui le porte
            {
                float solY = origine != null ? origine.position.y : 0f;
                Quaternion corps = Corps();
                Pose poche = Poche(YeuxStables(corps), corps, solY);
                if (retour)
                {
                    // Il revient dans la poche en un instant
                    Suivre(poche, 1f / 14f, false);
                    if ((transform.position - poche.position).sqrMagnitude < 0.0001f) retour = false;
                }
                else
                {
                    Suivre(poche, lissagePoche, true);
                }
            }
            PlacerAccessoires();
        }

        // Les yeux « tête droite » : là où seraient les yeux si la tête était droite et tournée comme le corps.
        // Quand on baisse la tête pour regarder sa poche, les yeux avancent et descendent : la poche, elle, ne bouge pas.
        private Vector3 YeuxStables(Quaternion corps)
        {
            Vector3 cou = tete.position - tete.rotation * CouVersYeux;
            return cou + corps * CouVersYeux;
        }

        // Va vers la place voulue en douceur, dans le repère du joueur (pas de retard quand il marche ou tourne).
        // Un grand écart (téléportation, rotation d'un coup) est suivi tout de suite.
        private void Suivre(Pose cible, float duree, bool sauterSiLoin)
        {
            Pose actuelle = VersJoueur(new Pose(transform.position, transform.rotation));
            Pose voulue = VersJoueur(cible);
            bool loin = (actuelle.position - voulue.position).sqrMagnitude > 0.3f * 0.3f || Quaternion.Angle(actuelle.rotation, voulue.rotation) > 30f;
            if (!placeConnue || duree <= 0f || (sauterSiLoin && loin))
            {
                transform.SetPositionAndRotation(cible.position, cible.rotation);
                placeConnue = true;
                return;
            }
            float k = 1f - Mathf.Exp(-Time.deltaTime / duree);
            Pose lissee = DuJoueur(new Pose(Vector3.Lerp(actuelle.position, voulue.position, k), Quaternion.Slerp(actuelle.rotation, voulue.rotation, k)));
            transform.SetPositionAndRotation(lissee.position, lissee.rotation);
        }

        private Pose VersJoueur(Pose monde)
        {
            if (origine == null) return monde;
            return new Pose(origine.InverseTransformPoint(monde.position), Quaternion.Inverse(origine.rotation) * monde.rotation);
        }

        private Pose DuJoueur(Pose locale)
        {
            if (origine == null) return locale;
            return new Pose(origine.TransformPoint(locale.position), origine.rotation * locale.rotation);
        }

        // Le repère bleu reste au-dessus du téléphone, quelle que soit sa position.
        // Les sous-titres du 911 s'affichent devant les yeux quand le téléphone est près du joueur (poche ou oreille),
        // sinon au-dessus du téléphone.
        public void PlacerAccessoires()
        {
            if (!accessoiresCherches || (repere != null && repere.parent != transform))
            {
                repere = transform.Find("Repere");
                rendusRepere = null;
                bulle = transform.Find("BulleTelephone");
                accessoiresCherches = true;
            }
            Initialiser();
            Vector3 centre = transform.TransformPoint(centreLocal);
            // Le repère flotte juste au-delà du haut du téléphone : il ne cache pas l'écran
            Vector3 haut = formeConnue ? transform.TransformDirection(axeLongueur).normalized : Vector3.up;
            if (repere != null)
            {
                repere.position = centre + haut * (demiLongueur + 0.05f);
                // Une fois en main, le repère ne sert plus : il cacherait l'écran du téléphone
                if (rendusRepere == null || rendusRepere.Length == 0) rendusRepere = repere.GetComponentsInChildren<Renderer>(true);
                bool montrer = !EnMain && !RemplaceParLaMontre;
                foreach (Renderer rendu in rendusRepere)
                    if (rendu != null && rendu.enabled != montrer) rendu.enabled = montrer;
            }
            if (bulle == null || tete == null) return;
            Vector3 versTelephone = centre - tete.position;
            if (versTelephone.sqrMagnitude < 0.6f * 0.6f) // Dans la poche de poitrine ou à l'oreille : lisible devant soi
            {
                // Dans la direction du regard, un peu sous le centre de la vue, et ils suivent doucement la tête.
                // Vidéo du 7 décembre : calculés à plat, ils restaient en haut de la vue quand on regardait la victime.
                Vector3 cible = PlaceSousTitres(tete);
                float suivi = 1f - Mathf.Exp(-6f * Time.deltaTime);
                bulle.position = bulleSuitLaTete ? Vector3.Lerp(bulle.position, cible, suivi) : cible;
                bulleSuitLaTete = true;
            }
            else
            {
                bulle.position = centre + Vector3.up * 0.3f;
                bulleSuitLaTete = false;
            }
        }

        /// <summary>Où se placent les sous-titres du 911 quand le téléphone est à la poche ou à l'oreille :
        /// à 0,6 m dans la direction du regard, 0,25 m sous le centre de la vue.</summary>
        public static Vector3 PlaceSousTitres(Transform tete)
        {
            return tete.position + tete.forward * 0.6f - tete.up * 0.25f;
        }

        private bool EstUnAccessoire(Transform t)
        {
            for (Transform p = t; p != null && p != transform; p = p.parent)
            {
                if (p.name == "Repere" || p.name == "BulleTelephone" || p.name == "EcranTexte" || p.name == "PointDePrise") return true;
            }
            return false;
        }

        /// <summary>Lâche le téléphone s'il est tenu et le remet dans la poche, tout de suite.</summary>
        public void Ranger()
        {
            if (grab != null && grab.isSelected && grab.interactionManager != null)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            retour = false;
            tenuALaMain = false;
            if (tete == null) return;
            Quaternion corps = Corps();
            Pose poche = Poche(YeuxStables(corps), corps, origine != null ? origine.position.y : 0f);
            transform.SetPositionAndRotation(poche.position, poche.rotation);
            placeConnue = true;
        }

        /// <summary>
        /// Une vraie main tient le téléphone (manettes posées, pouce et index serrés) : son centre est placé
        /// au point de prise, debout, l'écran tourné vers les yeux. À appeler à chaque image tant que la main le tient.
        /// </summary>
        public void TenirALaMain(Vector3 centre, Vector3 yeux)
        {
            Initialiser();
            bool dejaEnMain = tenuALaMain;
            tenuALaMain = true;
            retour = false;
            Quaternion rotation = transform.rotation;
            if (formeConnue)
            {
                Vector3 versYeux = yeux - centre;
                if (versYeux.sqrMagnitude < 1e-6f) versYeux = Vector3.back;
                versYeux.Normalize();
                Vector3 haut = Vector3.ProjectOnPlane(Vector3.up, versYeux);
                if (haut.sqrMagnitude < 1e-4f) haut = Vector3.forward;
                rotation = Quaternion.LookRotation(haut.normalized, versYeux) * Quaternion.Inverse(Quaternion.LookRotation(axeLongueur, axeFace));
            }
            Vector3 position = centre - rotation * Vector3.Scale(centreLocal, transform.lossyScale);
            // Le suivi des doigts tremble : le téléphone suit la main en douceur (la première image, il vient tout de suite)
            if (dejaEnMain) Suivre(new Pose(position, rotation), lissageMain, true);
            else transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>La vraie main lâche le téléphone : il retourne dans la poche.</summary>
        public void LacherDeLaMain()
        {
            if (!tenuALaMain) return;
            tenuALaMain = false;
            retour = true;
        }

        /// <summary>
        /// La place de la poche pour une tête à « positionTete », un corps tourné selon « corps » et un sol à « solY ».
        /// Publique pour l'outil de contrôle (photo de la poche sans lancer le jeu).
        /// </summary>
        public Pose Poche(Vector3 positionTete, Quaternion corps, float solY)
        {
            Initialiser();
            // Sous les yeux, sans jamais descendre sous 25 cm du sol (joueur assis ou couché)
            Vector3 decalage = new Vector3(cote * ecartCote, -sousLesYeux, versAvant);
            Vector3 centre = positionTete + corps * decalage;
            centre.y = Mathf.Max(centre.y, solY + 0.25f);
            Quaternion rotation = corps * RotationDansLaPoche(decalage);
            // Le centre du modèle (et pas son point d'origine, parfois au bout du téléphone) tombe sur la poche
            Vector3 position = centre - rotation * Vector3.Scale(centreLocal, transform.lossyScale);
            return new Pose(position, rotation);
        }

        // La direction du corps : elle suit la tête seulement quand celle-ci tourne beaucoup,
        // puis se recentre doucement. Mesurée par rapport à l'XR Origin : téléportation et rotation l'emportent aussitôt.
        private Quaternion Corps()
        {
            float lacetSol = origine != null ? origine.eulerAngles.y : 0f;
            Vector3 regard = tete.forward;
            regard.y = 0f;
            if (regard.sqrMagnitude > 0.0001f)
            {
                float lacetTete = Mathf.Atan2(regard.x, regard.z) * Mathf.Rad2Deg - lacetSol;
                if (!lacetConnu)
                {
                    lacetCorps = lacetTete;
                    lacetConnu = true;
                }
                float ecart = Mathf.DeltaAngle(lacetCorps, lacetTete);
                if (Mathf.Abs(ecart) > rotationTeteLibre) lacetCorps += ecart - Mathf.Sign(ecart) * rotationTeteLibre;
                lacetCorps = Mathf.LerpAngle(lacetCorps, lacetTete, 1f - Mathf.Exp(-recentrage * Time.deltaTime));
            }
            return Quaternion.Euler(0f, lacetSol + lacetCorps, 0f);
        }

        // Dans la poche, l'écran regarde les yeux du joueur et le haut du téléphone pointe vers le haut
        // (dans la scène, le modèle est debout : vu d'en haut, on n'en verrait que la tranche).
        // « decalage » : la poche par rapport aux yeux, dans le repère du corps.
        private Quaternion RotationDansLaPoche(Vector3 decalage)
        {
            if (!formeConnue) return rotationScene;
            Vector3 versYeux = (-decalage).normalized;
            Vector3 haut = Vector3.ProjectOnPlane(Vector3.up, versYeux);
            if (haut.sqrMagnitude < 0.0001f) haut = Vector3.forward;
            return Quaternion.LookRotation(haut.normalized, versYeux) * Quaternion.Inverse(Quaternion.LookRotation(axeLongueur, axeFace));
        }

        // Dans la main, on le tient comme un vrai téléphone : centré dans la main, debout, l'écran tourné vers soi
        // (la manette pointe vers l'avant : l'écran regarde vers l'arrière, donc vers le visage)
        private void CreerPointDePrise()
        {
            if (grab == null || grab.attachTransform != null || !formeConnue) return;
            var point = new GameObject("PointDePrise").transform;
            point.SetParent(transform, false);
            point.localPosition = centreLocal;
            point.localRotation = Quaternion.LookRotation(-axeFace, axeLongueur);
            grab.attachTransform = point;
        }

        // Les axes du modèle sont trouvés d'après sa forme : le plus long = la hauteur du téléphone,
        // le plus fin = son épaisseur (l'écran est d'un côté, « retourner » choisit lequel).
        private void Initialiser()
        {
            if (initialise) return;
            initialise = true;
            rotationScene = transform.rotation;
            centreLocal = Vector3.zero;

            // Le corps du téléphone : la plus grosse pièce du modèle. Ses axes donnent ceux du téléphone
            // (le modèle peut être penché dans son fichier : c'est le cas ici, d'environ 35°).
            MeshFilter corps = null;
            float plusGros = 0f;
            foreach (MeshFilter filtre in GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtre.sharedMesh == null || filtre.GetComponent<Renderer>() == null) continue;
                if (EstUnAccessoire(filtre.transform)) continue; // Repère et sous-titres : pas le téléphone
                Vector3 t = Taille(filtre);
                if (t.x * t.y * t.z > plusGros) { plusGros = t.x * t.y * t.z; corps = filtre; }
            }
            if (corps == null) return;

            Vector3 taille = Taille(corps);
            int axeLong = taille.x >= taille.y && taille.x >= taille.z ? 0 : taille.y >= taille.z ? 1 : 2;
            int axeFin = taille.x <= taille.y && taille.x <= taille.z ? 0 : taille.y <= taille.z ? 1 : 2;
            if (axeLong == axeFin) return; // Forme cubique : on garde l'orientation de la scène

            Vector3 centreMonde = corps.transform.TransformPoint(corps.sharedMesh.bounds.center);
            Vector3 longueurMonde = corps.transform.TransformDirection(Axe(axeLong)).normalized;
            Vector3 faceMonde = corps.transform.TransformDirection(Axe(axeFin)).normalized;

            // L'écran : la plus grande plaque plate du modèle, posée d'un côté du corps (l'autre côté est le dos)
            float plusGrandeAire = 0f, sens = 1f;
            Vector3 centreEcranMonde = centreMonde;
            foreach (MeshFilter filtre in GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtre == corps || filtre.sharedMesh == null || filtre.GetComponent<Renderer>() == null) continue;
                if (EstUnAccessoire(filtre.transform)) continue;
                Vector3 t = Taille(filtre);
                float plusPetite = Mathf.Min(t.x, Mathf.Min(t.y, t.z));
                float plusGrande = Mathf.Max(t.x, Mathf.Max(t.y, t.z));
                float aire = plusGrande * (t.x + t.y + t.z - plusPetite - plusGrande); // Les deux plus grandes dimensions
                if (plusPetite > 0.15f * plusGrande || aire <= plusGrandeAire) continue; // Pas plate, ou plus petite
                Vector3 centrePlaque = filtre.transform.TransformPoint(filtre.sharedMesh.bounds.center);
                float decalage = Vector3.Dot(centrePlaque - centreMonde, faceMonde);
                if (Mathf.Abs(decalage) < 1e-6f) continue;
                plusGrandeAire = aire;
                sens = Mathf.Sign(decalage);
                centreEcranMonde = centrePlaque;
            }
            if (plusGrandeAire <= 0f || retourner)
            {
                // Pas d'écran repéré (ou côté choisi à la main) : l'écran est la face du corps
                if (retourner) sens = -sens;
                centreEcranMonde = centreMonde + faceMonde * (sens * taille[axeFin] * 0.5f);
            }

            demiLongueur = taille[axeLong] * 0.5f;
            largeurEcran = taille[3 - axeLong - axeFin];
            centreEcranLocal = transform.InverseTransformPoint(centreEcranMonde + faceMonde * (sens * 0.0015f));
            centreLocal = transform.InverseTransformPoint(centreMonde);
            axeLongueur = transform.InverseTransformDirection(longueurMonde).normalized;
            axeFace = transform.InverseTransformDirection(faceMonde * sens).normalized;
            formeConnue = true;
        }

        // Taille réelle d'une pièce dans ses propres axes (taille du maillage × échelle)
        private static Vector3 Taille(MeshFilter filtre)
        {
            Vector3 echelle = filtre.transform.lossyScale;
            return Vector3.Scale(filtre.sharedMesh.bounds.size, new Vector3(Mathf.Abs(echelle.x), Mathf.Abs(echelle.y), Mathf.Abs(echelle.z)));
        }

        private static Vector3 Axe(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
    }
}
