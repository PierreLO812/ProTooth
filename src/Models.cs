// Établi — AGPL-3.0
// Modele de donnees persistees. Regles :
//  - champs publics (compatibles FastJsonWriter / JavaScriptSerializer) ;
//  - identifiants persistes 100% ASCII, sans accent ni espace ;
//  - montants en centimes (long), taux de TVA en points de base (int,
//    2000 = 20 %), quantites de stock en milliemes (long, 1000 = 1 unite) ;
//  - dates "yyyy-MM-dd", horodatages UTC "yyyy-MM-ddTHH:mm:ssZ" ;
//  - aucun NIR, aucune donnee de securite sociale (hors perimetre).
using System;
using System.Collections.Generic;

namespace Etabli
{
    // Horloge injectable : tous les tests simulent le temps via Clock.Now.
    public static class Clock
    {
        public static Func<DateTime> Now = delegate { return DateTime.Now; };
        public static DateTime Utc()
        {
            return Now().ToUniversalTime();
        }
        public static string Today()
        {
            return Now().ToString("yyyy-MM-dd");
        }
        public static string Iso()
        {
            return Now().ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");
        }
        public static void Reset()
        {
            Now = delegate { return DateTime.Now; };
        }
    }

    // Reglages du laboratoire (fiche laboratory).
    public class LabSettings
    {
        public string RaisonSociale = "";
        public string FormeJuridique = "";
        public string Capital = "";
        public string Siret = "";
        public string Adresse = "";
        public string CodePostal = "";
        public string Ville = "";
        public string Telephone = "";
        public string Email = "";
        public List<SiteFab> SitesFabrication = new List<SiteFab>();
        public string NumeroAnsm = "";
        public string DateDeclarationAnsm = "";
        public string ResponsableMdr = "";          // UserId
        public string MentionsLegales = "";
        public string RegimeTvaDefaut = "exonere_261_4_1";
        public string TextePenalitesRetard = "Trois fois le taux d'intérêt légal";
        public int ConservationAnsDefaut = 10;
        public string ConfidentialitePatient = "code";   // "code" | "nom"
        public string DossierInbox = "";
        public int JoursPaiementDefaut = 30;
        public string DeclarationTexte = "";        // texte legal parametrable (MDR)
        public string ExigencesParticulieres = "";   // champ libre Annexe I / organisme notifie
        public int IndemniteRecouvrementCents = 4000;
        public string EscompteTexte = "Pas d'escompte pour paiement anticipé";
        public string CategorieOperationDefaut = "livraison de biens et prestations de services";
        public bool UpdateCheckEnabled = false;     // hors ligne par defaut
        public string TrialStartedAt = "";          // yyyy-MM-dd (essai 14 j)
        public string TrialLastSeenUtc = "";        // yyyy-MM-dd (M5 : dernier jour vu)
        public string LastDailyBackup = "";
        public string LastWeeklyBackup = "";
        public string LastMonthlyBackup = "";
        public string BackupFolder = "";
        public bool BackupOnExit = true;
        public int SessionLockMinutes = 15;
        public int ArchiveApresMois = 12;
        public Dictionary<string, string> AliasMateriaux = new Dictionary<string, string>();
        public string AtelierKey = "";              // cle d'atelier (chiffree, M13)
        public string InboxMoveMode = "deplacer";   // "deplacer" | "supprimer"
        public Dictionary<string, string> StationClocks = new Dictionary<string, string>();
        public Dictionary<string, string> Misc = new Dictionary<string, string>();
    }

    public class SiteFab
    {
        public string Nom = "";
        public string Adresse = "";
        public string Pays = "France";
    }

    public class User
    {
        public string Id = "";
        public string Login = "";
        public string DisplayName = "";
        public string Role = "technicien";           // gerant|technicien|secretariat|lecture
        public string PasswordHash = "";
        public bool Actif = true;
        public string TechnicianInitials = "";
        public string CreatedAt = "";
        public int FailedCount = 0;
        public string LastFailAt = "";
    }

    public class Client
    {
        public string Id = "";
        public string Code = "";
        public string Nom = "";
        public string AdresseFacturation = "";
        public string AdresseLivraison = "";
        public string CodePostal = "";
        public string Ville = "";
        public string Contact = "";
        public string Email = "";
        public string Telephone = "";
        public string Siret = "";
        public string TourId = "";
        public string JoursLivraison = "";
        public int RemiseBp = 0;                     // remise client a la facturation
        public int JoursPaiement = 30;
        public string RegimeTva = "";
        public string Notes = "";
        public string KeyFingerprint = "";           // derniere cle de confiance (dentkey)
        public bool Actif = true;
        public string CreatedAt = "";
    }

    public class Prescripteur
    {
        public string Id = "";
        public string ClientId = "";
        public string Nom = "";
        public string Rpps = "";
        public string KeyFingerprint = "";
        public bool Actif = true;
    }

    public class Patient
    {
        public string Id = "";
        public string Code = "";                     // P-00123, unique, jamais de NIR
        public string Initiales = "";
        public string Nom = "";
        public string Prenom = "";
        public int AnneeNaissance = 0;                // 0 = inconnue
        public string ClientId = "";
        public string CreatedAt = "";
    }

    public class Produit
    {
        public string Id = "";
        public string Code = "";
        public string Libelle = "";
        public string Famille = "fixe";               // fixe|amovible|implant|ortho|gouttiere|reparation|autre
        public long PrixHtCents = 0;                  // prix catalogue (a renseigner par le labo)
        public int TvaBp = 2000;
        public string RegimeTva = "exonere_261_4_1";  // exonere_261_4_1|normal|franchise_293b|autre
        public string MentionTva = "";
        public bool DispositifSurMesure = true;
        public bool Implantable = false;              // vrai => conservation 15 ans
        public int DureeStdHeures = 48;
        public string KitId = "";
        public bool Actif = true;
        public string UnitePar = "dent";              // dent | ensemble
        public List<string> Aliases = new List<string>();
        public List<string> PointsControle = new List<string>();
    }

    public class TarifClient
    {
        public string ClientId = "";
        public string ProduitId = "";
        public long PrixHtCents = 0;
    }

    public class PalierRemise
    {
        public string Id = "";
        public string ClientId = "";                 // vide = palier general
        public long SeuilCents = 0;
        public int RemiseBp = 0;
    }

    public class KitMateriau
    {
        public string MateriauId = "";
        public long QuantiteMilli = 0;
    }

    public class Kit
    {
        public string Id = "";
        public string Libelle = "";
        public List<KitMateriau> Materiaux = new List<KitMateriau>();
        public List<string> Etapes = new List<string>();   // ModeleEtapeId
    }

    public class ModeleEtape
    {
        public string Id = "";
        public string ProduitId = "";
        public int Ordre = 0;
        public string Libelle = "";
        public string Poste = "cao";                 // cao|usinage|impression|ceramique|finition|controle|expedition
        public int DureeMin = 30;
        public bool SousTraitable = false;
    }

    public class Travail
    {
        public string Id = "";
        public string Numero = "";                   // TR-AAAA-NNNNN
        public string ClientId = "";
        public string PrescripteurId = "";
        public string PatientId = "";
        public string Statut = "recu";               // recu|planifie|en_cours|controle|pret|livre|facture|annule
        public bool EnEssayage = false;
        public string RefaitDe = "";                 // TravailId si refait
        public string CauseRefait = "";
        public string DateReception = "";
        public string DateEssayage = "";
        public string DateLivraisonPromise = "";
        public string DateLivraisonReelle = "";
        public string Origine = "manuel";            // manuel|dentpack|inbox
        public string PackageId = "";
        public string ExternalRef = "";              // reference du cabinet (dentpack)
        public bool Urgent = false;
        public string Instructions = "";
        public string Notes = "";
        public string CreatedBy = "";
        public string CreatedAt = "";
        public int ArchiveAnnee = 0;                 // 0 = actif
    }

    public class LigneTravail
    {
        public string Id = "";
        public string TravailId = "";
        public string ProduitId = "";
        public string Designation = "";              // ligne libre "a qualifier" si ProduitId vide
        public string Dents = "";                    // FDI "36,37"
        public string Teinte = "";
        public string Materiau = "";
        public int Quantite = 1;
        public long PrixHtCents = 0;                 // fige a la creation
        public int TvaBp = 2000;
        public string RegimeTva = "";
        public string MentionTva = "";
        public string Notes = "";
    }

    public class Tache
    {
        public string Id = "";
        public string TravailId = "";
        public string LigneId = "";
        public string ModeleEtapeId = "";
        public string Libelle = "";
        public string Poste = "cao";
        public string OperateurId = "";
        public string Statut = "a_faire";            // a_faire|en_cours|fait
        public int Ordre = 0;
        public string DebutUtc = "";
        public string FinUtc = "";
        public long DureeSec = 0;
        public string SousTraitant = "";
        public string SousTraitantPays = "";
        public string ResultatControle = "";         // conforme|non_conforme|retouche
        public string Notes = "";
    }

    public class Materiau
    {
        public string Id = "";
        public string Fabricant = "";
        public string Reference = "";
        public string Libelle = "";
        public bool MarquageCe = true;
        public string Indication = "";
        public string UdiDi = "";
        public string NoticeFileId = "";
        public long SeuilMilli = 0;
        public string Unite = "g";
        public bool Traceable = true;                // exige un lot sur les lignes MDR
        public string Gtin = "";                     // pour le scan GS1
        public bool Actif = true;
        public List<string> Alias = new List<string>();
    }

    public class Lot
    {
        public string Id = "";
        public string MateriauId = "";
        public string Numero = "";
        public string PeremptionDate = "";           // yyyy-MM-dd
        public long QuantiteMilli = 0;
        public string Statut = "ok";                 // ok|quarantaine|rappele
        public string MotifRappel = "";
        public string DateRappel = "";
        public string ReceptionDate = "";
    }

    public class MouvementStock
    {
        public string Id = "";
        public string LotId = "";
        public long DeltaMilli = 0;
        public string Motif = "entree";              // entree|sortie_travail|correction|perte
        public string TravailId = "";
        public string UserId = "";
        public string Utc = "";
    }

    public class UtilisationLot
    {
        public string Id = "";
        public string TravailId = "";
        public string LigneId = "";
        public string LotId = "";
        public long QuantiteMilli = 0;
        public string OperateurId = "";
        public string Utc = "";
    }

    // Instantane fige d'une declaration de conformite (Annexe XIII).
    public class DeclarationSnap
    {
        public string FabricantNom = "";
        public string FabricantAdresse = "";
        public List<SiteFab> Sites = new List<SiteFab>();
        public string SousTraitants = "";
        public string TravailNumero = "";
        public string Designation = "";
        public string Dents = "";
        public string Quantite = "";
        public List<SnapMateriau> Materiaux = new List<SnapMateriau>();
        public string PatientCode = "";
        public string PatientNom = "";
        public string PraticienNom = "";
        public string PraticienRpps = "";
        public string Etablissement = "";
        public string Caracteristiques = "";
        public string TexteDeclaration = "";
        public string ExigencesNonSatisfaites = "";
        public string ExigencesNotifie = "";
        public string LieuFabrication = "";
        public string NumeroAnsm = "";
        public string DateAnsm = "";
        public string DateLivraison = "";
    }

    public class SnapMateriau
    {
        public string Nom = "";
        public string Fabricant = "";
        public string Reference = "";
        public string Lot = "";
        public bool MarquageCe = false;
        public string UdiDi = "";
    }

    public class Declaration
    {
        public string Id = "";
        public string TravailId = "";
        public int Version = 1;
        public string Numero = "";                   // DC-AAAA-NNNNN-vN
        public DeclarationSnap Instantane = new DeclarationSnap();
        public string SignataireId = "";
        public string SignataireNom = "";
        public string SigneUtc = "";
        public string PdfFileId = "";
        public string PdfSha256 = "";
        public string Remplace = "";                 // Id de la version precedente
        public string Motif = "";
    }

    public class FichierRef
    {
        public string Id = "";
        public string TravailId = "";
        public string Nom = "";
        public string Type = "autre";                // scan|pdf|photo|autre
        public long TailleOctets = 0;
        public string Sha256 = "";
        public int Version = 1;
        public string StorageKey = "";               // GUID dans files\
        public string Utc = "";
        public string ParUser = "";
    }

    public class BonLigne
    {
        public string TravailId = "";
        public string TravailNumero = "";
        public string Libelle = "";
        public long PrixHtCents = 0;
        public int TvaBp = 2000;
        public string RegimeTva = "";
    }

    public class BonLivraison
    {
        public string Id = "";
        public string Numero = "";                   // BL-AAAA-NNNNN
        public string ClientId = "";
        public string Date = "";
        public string Mode = "remise";              // tournee|transporteur|remise
        public string Transporteur = "";
        public string NumeroSuivi = "";
        public string RemisA = "";
        public string RemisUtc = "";
        public string TourneeId = "";
        public List<BonLigne> Lignes = new List<BonLigne>();
        public string FactureId = "";
        public string SignatureFileId = "";          // PNG chiffre (ecran tactile)
        public bool Livre = false;
    }

    public class Arret
    {
        public string ClientId = "";
        public string Creneau = "";
        public int Ordre = 0;
    }

    public class Tournee
    {
        public string Id = "";
        public string Nom = "";
        public string Jours = "";
        public string Chauffeur = "";
        public List<Arret> Arrets = new List<Arret>();
    }

    public class FactureLigne
    {
        public string Designation = "";
        public int Quantite = 1;
        public long PrixHtCents = 0;
        public int RemiseBp = 0;
        public int TvaBp = 2000;
        public string RegimeTva = "";
        public string MentionTva = "";
        public string BlNumero = "";
        public string TravailNumero = "";
        public long TotalHtCents = 0;                // apres remise, fige a l emission
    }

    public class Facture
    {
        public string Id = "";
        public string Numero = "";                   // FA-AAAA-NNNNN ou AV-...
        public string TypeFacture = "facture";       // facture | avoir
        public string AvoirDe = "";                  // FactureId si avoir
        public string ClientId = "";
        public string Periode = "";                  // AAAA-MM
        public string DateEmission = "";
        public string EmiseUtc = "";
        public string Statut = "brouillon";          // brouillon | emise
        public List<FactureLigne> Lignes = new List<FactureLigne>();
        public Dictionary<string, long> TotauxParTaux = new Dictionary<string, long>();
        public long TotalHt = 0;
        public long TotalTva = 0;
        public long TotalTtc = 0;
        public string MentionsLegales = "";
        public string AdresseLivraison = "";
        public string DateEcheance = "";
        public string CategorieOperation = "";
        public string Notes = "";
    }

    public class Imputation
    {
        public string FactureId = "";
        public long MontantCents = 0;
    }

    public class Reglement
    {
        public string Id = "";
        public string Numero = "";                   // RG-AAAA-NNNNN
        public string ClientId = "";
        public string Date = "";
        public long MontantCents = 0;
        public string Mode = "virement";             // cheque|virement|cb|especes|autre
        public string Reference = "";
        public List<Imputation> Imputations = new List<Imputation>();
        public bool Contrepasse = false;
        public string ContrepasseMotif = "";
    }

    public class Incident
    {
        public string Id = "";
        public string Type = "incident";             // reclamation|non_conformite|incident|autre
        public string TravailId = "";
        public string LotId = "";
        public string Description = "";
        public string Gravite = "";
        public string Mesures = "";
        public string DateOuverture = "";
        public string DateCloture = "";
        public string DeclareAutorites = "";
    }

    // Entree d audit : chaque entree hache la precedente (chaine inverifiable).
    public class AuditEntry
    {
        public int Seq = 0;
        public string Id = "";
        public string Utc = "";
        public string UserId = "";
        public string UserName = "";
        public string Action = "";
        public string Cible = "";                    // type d objet
        public string EntityId = "";
        public string Detail = "";
        public string HashPrecedent = "";
        public string Hash = "";
        public string StationId = "";
        public bool TrustedClock = false;
    }

    // Journal des echanges .dentpack (import et export).
    public class EchangePaquet
    {
        public string Id = "";
        public string PackageId = "";
        public string Sens = "in";                  // in | out
        public string Kind = "";                    // workorder|conformity|status
        public string FingerprintCle = "";
        public string Resultat = "";
        public string Utc = "";
        public string TravailId = "";
    }

    // Index minimal d un travail archive (archive-AAAA.etdb).
    public class IndexTravail
    {
        public string TravailId = "";
        public string Numero = "";
        public string ClientId = "";
        public string PatientCode = "";
        public string DateLivraison = "";
        public int ArchiveAnnee = 0;
        public List<string> LotIds = new List<string>();
        public List<string> DeclarationVersions = new List<string>();
    }

    // Identite d echange RSA-2048 (dentpack). La cle privee reste dans le
    // conteneur chiffre ; la cle publique s exporte en .dentkey.
    public class ExchangeIdentity
    {
        public string Name = "";
        public string Role = "labo";                 // cabinet | labo
        public string Siret = "";
        public string PublicKeyXml = "";
        public string PrivateKeyCipher = "";         // chiffre avec la cle maitresse
        public string Fingerprint = "";
        public string CreatedAt = "";
    }

    // Operateur d atelier (M13) : PIN Sale par empreinte, jamais en clair.
    public class AtelierOperator
    {
        public string UserId = "";
        public string Initials = "";
        public string PinHash = "";                  // empreinte salee du PIN 4 chiffres
        public bool Actif = true;
    }

    // Etat de l espace de travail par utilisateur (onglets ouverts).
    public class WorkspaceState
    {
        public string UserId = "";
        public List<string> OpenTabs = new List<string>();
        public string Detached = "";
    }
}
