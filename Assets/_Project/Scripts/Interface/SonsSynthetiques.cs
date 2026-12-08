using System;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Petits sons fabriqués par le code : aucun fichier à télécharger, aucune licence.
    /// Bip (métronome), bip aigu (DEA), validation (étape réussie), sirène d'ambulance,
    /// et les bruits de l'accident : moteur, crissement de pneus, choc, klaxon.
    /// On pourra les remplacer plus tard par de vrais enregistrements.
    /// </summary>
    public static class SonsSynthetiques
    {
        private const int Frequence = 44100;

        private static AudioClip bip;
        private static AudioClip bipAigu;
        private static AudioClip validation;
        private static AudioClip sirene;

        /// <summary>Bip court et grave : le métronome de la RCR.</summary>
        public static AudioClip Bip
        {
            get
            {
                if (bip == null) bip = Creer("Bip", 0.07f, (t, d) => Sinus(880f, t) * Enveloppe(t, d));
                return bip;
            }
        }

        /// <summary>Bip aigu : les signaux du DEA.</summary>
        public static AudioClip BipAigu
        {
            get
            {
                if (bipAigu == null) bipAigu = Creer("BipAigu", 0.15f, (t, d) => Sinus(1320f, t) * Enveloppe(t, d));
                return bipAigu;
            }
        }

        /// <summary>Deux notes montantes : une étape est réussie.</summary>
        public static AudioClip Validation
        {
            get
            {
                if (validation == null)
                {
                    validation = Creer("Validation", 0.24f, (t, d) =>
                        t < 0.11f ? Sinus(660f, t) * Enveloppe(t, 0.11f)
                                  : Sinus(990f, t) * Enveloppe(t - 0.11f, d - 0.11f));
                }
                return validation;
            }
        }

        /// <summary>Sirène « pin-pon » qui boucle : l'ambulance arrive.</summary>
        public static AudioClip Sirene
        {
            get
            {
                if (sirene == null)
                {
                    sirene = Creer("Sirene", 2f, (t, d) =>
                    {
                        float note = (t % 1f) < 0.5f ? 650f : 870f;
                        return 0.35f * (Sinus(note, t) + 0.3f * Sinus(note * 2f, t));
                    });
                }
                return sirene;
            }
        }

        private static AudioClip moteur;
        private static AudioClip crissement;
        private static AudioClip choc;
        private static AudioClip klaxon;
        private static readonly System.Random hasard = new System.Random(7);

        /// <summary>Ronronnement de moteur qui boucle (la voiture qui roule).</summary>
        public static AudioClip Moteur
        {
            get
            {
                if (moteur == null)
                {
                    // Fréquences entières sur 1 s : la boucle se raccorde sans clic
                    moteur = Creer("Moteur", 1f, (t, d) =>
                        0.22f * Scie(46f, t) + 0.12f * Scie(92f, t) + 0.06f * Sinus(184f, t) + 0.05f * Bruit());
                }
                return moteur;
            }
        }

        /// <summary>Crissement de pneus : la voiture freine trop tard.</summary>
        public static AudioClip Crissement
        {
            get
            {
                if (crissement == null)
                {
                    crissement = Creer("Crissement", 1.3f, (t, d) =>
                    {
                        float vibrato = 2900f + 250f * Mathf.Sin(2f * Mathf.PI * 7f * t);
                        float volume = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((d - t) / 0.25f);
                        return volume * (0.3f * Mathf.Sin(2f * Mathf.PI * vibrato * t) + 0.12f * Bruit());
                    });
                }
                return crissement;
            }
        }

        /// <summary>Choc sourd : la voiture heurte le piéton.</summary>
        public static AudioClip Choc
        {
            get
            {
                if (choc == null)
                {
                    choc = Creer("Choc", 0.45f, (t, d) =>
                    {
                        float amorti = Mathf.Exp(-t * 11f);
                        return amorti * (0.8f * Sinus(62f, t) + 0.35f * Sinus(118f, t)) + Mathf.Exp(-t * 40f) * 0.5f * Bruit();
                    });
                }
                return choc;
            }
        }

        /// <summary>Claque sèche (gifle) : un bruit très court qui s'éteint vite, avec un peu de « chair » grave.</summary>
        public static AudioClip Claque
        {
            get
            {
                if (claque == null)
                {
                    claque = Creer("Claque", 0.18f, (t, d) =>
                        Mathf.Exp(-t * 65f) * (0.85f * Bruit() + 0.3f * Sinus(210f, t)) + Mathf.Exp(-t * 25f) * 0.15f * Sinus(140f, t));
                }
                return claque;
            }
        }

        private static AudioClip claque;
        private static AudioClip ville;

        /// <summary>
        /// Bruit de fond de la ville, qui boucle (8 s) : grondement sourd de la circulation, deux voitures qui passent au loin,
        /// un peu de souffle. Doux : on l'entend sans qu'il gêne les répliques.
        /// </summary>
        public static AudioClip Ville
        {
            get
            {
                if (ville != null) return ville;
                const float duree = 8f, fondu = 0.5f;
                int n = Mathf.CeilToInt(duree * Frequence), f = Mathf.CeilToInt(fondu * Frequence);
                var brut = new float[n + f];
                float grave = 0f, moyen = 0f;
                for (int i = 0; i < brut.Length; i++)
                {
                    float t = i / (float)Frequence;
                    grave = grave * 0.9985f + Bruit() * 0.02f;   // Grondement (bruit « brun » très grave)
                    moyen = moyen * 0.97f + Bruit() * 0.05f;      // Rumeur de la circulation
                    // Deux voitures qui passent : la rumeur monte puis redescend (une à 2 s, une à 5,5 s)
                    float passage = 0.35f * Mathf.Exp(-Mathf.Pow((t % duree - 2f) / 0.9f, 2f))
                                    + 0.25f * Mathf.Exp(-Mathf.Pow((t % duree - 5.5f) / 1.2f, 2f));
                    brut[i] = 2.2f * grave + (0.6f + passage) * moyen + 0.015f * Bruit();
                }
                // La fin se fond dans le début : la boucle ne claque pas
                var donnees = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float v = brut[i];
                    if (i < f)
                    {
                        float k = i / (float)f;
                        v = brut[i] * k + brut[n + i] * (1f - k);
                    }
                    donnees[i] = Mathf.Clamp(v * 0.4f, -1f, 1f);
                }
                ville = AudioClip.Create("Ville", n, 1, Frequence, false);
                ville.SetData(donnees, 0);
                return ville;
            }
        }

        /// <summary>Coup de klaxon.</summary>
        public static AudioClip Klaxon
        {
            get
            {
                if (klaxon == null)
                {
                    klaxon = Creer("Klaxon", 0.6f, (t, d) =>
                        Enveloppe(t, d) * 0.8f * (Mathf.Sign(Sinus(415f, t)) + Mathf.Sign(Sinus(523f, t))) * 0.5f);
                }
                return klaxon;
            }
        }

        private static AudioClip Creer(string nom, float duree, Func<float, float, float> onde)
        {
            int echantillons = Mathf.CeilToInt(duree * Frequence);
            var donnees = new float[echantillons];
            for (int i = 0; i < echantillons; i++)
                donnees[i] = Mathf.Clamp(onde(i / (float)Frequence, duree), -1f, 1f);

            AudioClip clip = AudioClip.Create(nom, echantillons, 1, Frequence, false);
            clip.SetData(donnees, 0);
            return clip;
        }

        private static float Sinus(float frequence, float t) => Mathf.Sin(2f * Mathf.PI * frequence * t);

        // Dent de scie : son plus « mécanique » qu'un sinus
        private static float Scie(float frequence, float t) => 2f * (t * frequence - Mathf.Floor(t * frequence + 0.5f));

        private static float Bruit() => (float)(hasard.NextDouble() * 2.0 - 1.0);

        // Montée et descente rapides : pas de « clic » au début ni à la fin du son
        private static float Enveloppe(float t, float duree)
        {
            float attaque = Mathf.Clamp01(t / 0.005f);
            float fin = Mathf.Clamp01((duree - t) / 0.03f);
            return 0.5f * attaque * fin;
        }
    }
}
