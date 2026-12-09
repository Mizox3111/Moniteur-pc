using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;

namespace MoniteurPC;

// Fenêtre principale du moniteur.
// Elle lit les capteurs avec LibreHardwareMonitor, puis affiche les valeurs
// dans les TextBlock définis dans MainWindow.xaml, toutes les secondes.
public partial class MainWindow : Window
{
    // "Computer" est l'objet principal de LibreHardwareMonitor :
    // il représente le PC et donne accès à ses capteurs (CPU, GPU, RAM...).
    private readonly Computer _ordinateur;

    // "DispatcherTimer" est une minuterie WPF : elle déclenche un événement
    // régulièrement, ici toutes les secondes, sur le fil de l'interface.
    private readonly DispatcherTimer _minuterie;

    // Historique pour le graphique : les 60 dernières valeurs d'utilisation
    // (une par seconde). Une "Queue" est une file : on ajoute à la fin et
    // on retire au début quand elle dépasse 60 valeurs, donc la courbe
    // glisse vers la gauche au fil du temps.
    private const int NombrePointsGraphique = 60;
    private readonly Queue<float> _historiqueCpu = new();
    private readonly Queue<float> _historiqueGpu = new();

    public MainWindow()
    {
        InitializeComponent();

        // On dit à LibreHardwareMonitor quels composants on veut surveiller.
        // Sans ces lignes, aucun capteur ne sera visible.
        _ordinateur = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true
        };

        try
        {
            // On ouvre l'accès aux capteurs. À faire une seule fois au démarrage.
            _ordinateur.Open();
        }
        catch (Exception ex)
        {
            // Si l'ouverture échoue, on ne plante pas : on l'indique à l'écran.
            TxtStatut.Text = "Impossible d'ouvrir les capteurs : " + ex.Message;
        }

        // On met à jour les valeurs tout de suite, sans attendre la première seconde.
        MettreAJourValeurs();

        // Puis on relance la mise à jour toutes les secondes.
        _minuterie = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _minuterie.Tick += (_, _) => MettreAJourValeurs();
        _minuterie.Start();

        // Quand la fenêtre se ferme, on arrête proprement la minuterie
        // et on libère l'accès aux capteurs.
        Closed += (_, _) =>
        {
            _minuterie.Stop();
            try
            {
                _ordinateur.Close();
            }
            catch
            {
                // Rien à faire ici : on ferme juste l'application proprement.
            }
        };
    }

    // Lit tous les capteurs et met à jour les textes affichés à l'écran.
    private void MettreAJourValeurs()
    {
        try
        {
            // "Update" demande à chaque composant de relire ses capteurs.
            // Sans cette ligne, les valeurs resteraient figées.
            _ordinateur.Accept(new VisiteurMiseAJour());

            // --- CPU ---
            // Charge : on cherche le capteur "CPU Total" (charge globale du processeur).
            float? chargeCpu = TrouverCapteur(HardwareType.Cpu, SensorType.Load, "CPU Total");
            // Température : on préfère "CPU Package", sinon on prend la première température trouvée.
            float? temperatureCpu = TrouverCapteur(HardwareType.Cpu, SensorType.Temperature, "CPU Package")
                ?? TrouverCapteur(HardwareType.Cpu, SensorType.Temperature, null);

            // --- GPU ---
            // La carte graphique peut être NVIDIA ou AMD : on cherche dans les deux.
            float? chargeGpu = TrouverCapteur(HardwareType.GpuNvidia, SensorType.Load, "GPU Core")
                ?? TrouverCapteur(HardwareType.GpuAmd, SensorType.Load, "GPU Core")
                ?? TrouverCapteur(HardwareType.GpuNvidia, SensorType.Load, null)
                ?? TrouverCapteur(HardwareType.GpuAmd, SensorType.Load, null);
            float? temperatureGpu = TrouverCapteur(HardwareType.GpuNvidia, SensorType.Temperature, null)
                ?? TrouverCapteur(HardwareType.GpuAmd, SensorType.Temperature, null);

            // --- RAM ---
            // "Memory" donne le pourcentage utilisé. "Used Memory" et
            // "Available Memory" donnent des quantités en Go.
            float? chargeRam = TrouverCapteur(HardwareType.Memory, SensorType.Load, "Memory");
            float? ramUtilisee = TrouverCapteur(HardwareType.Memory, SensorType.Data, "Used Memory");
            float? ramDisponible = TrouverCapteur(HardwareType.Memory, SensorType.Data, "Available Memory");

            // --- Graphique ---
            // On mémorise chaque nouvelle valeur, puis on redessine les courbes.
            AjouterPoint(_historiqueCpu, chargeCpu);
            AjouterPoint(_historiqueGpu, chargeGpu);
            DessinerCourbe(CourbeCpu, _historiqueCpu);
            DessinerCourbe(CourbeGpu, _historiqueGpu);

            // --- Affichage ---
            // "—" s'affiche quand un capteur est absent sur ce PC : on ne plante pas.
            TxtCpuUtilisation.Text = FormaterPourcentage(chargeCpu);
            TxtCpuTemperature.Text = FormaterTemperature(temperatureCpu);
            TxtGpuUtilisation.Text = FormaterPourcentage(chargeGpu);
            TxtGpuTemperature.Text = FormaterTemperature(temperatureGpu);
            TxtRamPourcentage.Text = FormaterPourcentage(chargeRam);

            if (ramUtilisee.HasValue && ramDisponible.HasValue)
            {
                float ramTotale = ramUtilisee.Value + ramDisponible.Value;
                TxtRamUtilisee.Text = $"{ramUtilisee.Value:F1} Go / {ramTotale:F1} Go";
            }
            else if (ramUtilisee.HasValue)
            {
                TxtRamUtilisee.Text = $"{ramUtilisee.Value:F1} Go";
            }
            else
            {
                TxtRamUtilisee.Text = "—";
            }

            TxtDerniereMaj.Text = "Dernière mise à jour : " + DateTime.Now.ToString("HH:mm:ss");
        }
        catch
        {
            // En cas d'erreur de lecture, on affiche "—" plutôt que de fermer l'application.
            TxtCpuUtilisation.Text = "—";
            TxtCpuTemperature.Text = "—";
            TxtGpuUtilisation.Text = "—";
            TxtGpuTemperature.Text = "—";
            TxtRamUtilisee.Text = "—";
            TxtRamPourcentage.Text = "—";
        }
    }

    // Ajoute une valeur à l'historique du graphique.
    // Si le capteur est absent ce coup-ci, on répète la dernière valeur
    // au lieu de tomber à 0 %, pour ne pas fausser la courbe.
    private static void AjouterPoint(Queue<float> historique, float? valeur)
    {
        if (valeur.HasValue)
        {
            historique.Enqueue(valeur.Value);
        }
        else if (historique.Count > 0)
        {
            historique.Enqueue(historique.Last());
        }

        while (historique.Count > NombrePointsGraphique)
        {
            historique.Dequeue();
        }
    }

    // Redessine une courbe (Polyline) à partir de son historique.
    // Chaque valeur devient un point : en abscisse le temps (de gauche
    // à droite, la plus récente à droite), en ordonnée le pourcentage
    // (0 % en bas du Canvas, 100 % en haut — l'axe Y est inversé en WPF).
    private void DessinerCourbe(System.Windows.Shapes.Polyline courbe, Queue<float> historique)
    {
        double largeur = CanvasGraphique.Width;
        double hauteur = CanvasGraphique.Height;
        var points = new PointCollection();

        int index = 0;
        foreach (float valeur in historique)
        {
            double x = historique.Count <= 1
                ? 0
                : index * largeur / (NombrePointsGraphique - 1);
            double y = hauteur - Math.Clamp(valeur, 0, 100) / 100.0 * hauteur;
            points.Add(new Point(x, y));
            index++;
        }

        courbe.Points = points;
    }

    // Cherche la valeur d'un capteur précis.
    // - typeMateriel : Cpu, GpuNvidia, GpuAmd, Memory...
    // - typeCapteur : Load (charge), Temperature, Data (quantité)...
    // - nomContient : une partie du nom à chercher, ou null pour prendre le premier trouvé.
    // Renvoie null si le capteur n'existe pas sur ce PC.
    private float? TrouverCapteur(HardwareType typeMateriel, SensorType typeCapteur, string? nomContient)
    {
        foreach (IHardware materiel in _ordinateur.Hardware)
        {
            if (materiel.HardwareType != typeMateriel)
            {
                continue;
            }

            foreach (ISensor capteur in materiel.Sensors)
            {
                if (capteur.SensorType != typeCapteur)
                {
                    continue;
                }

                if (nomContient != null && !capteur.Name.Contains(nomContient, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // "Value" est null quand le capteur n'a pas encore de mesure.
                if (capteur.Value.HasValue)
                {
                    return capteur.Value.Value;
                }
            }
        }

        return null;
    }

    // Met en forme un pourcentage, ou "—" si la valeur est absente.
    private static string FormaterPourcentage(float? valeur)
    {
        return valeur.HasValue ? $"{valeur.Value:F0} %" : "—";
    }

    // Met en forme une température en °C, ou "—" si la valeur est absente.
    private static string FormaterTemperature(float? valeur)
    {
        return valeur.HasValue ? $"{valeur.Value:F1} °C" : "—";
    }

    // Petit visiteur qui demande à chaque composant de mettre à jour ses capteurs.
    // C'est la façon standard de faire avec LibreHardwareMonitor.
    private sealed class VisiteurMiseAJour : IVisitor
    {
        public void VisitComputer(IComputer ordinateur)
        {
            ordinateur.Traverse(this);
        }

        public void VisitHardware(IHardware materiel)
        {
            materiel.Update();
            foreach (IHardware sousMateriel in materiel.SubHardware)
            {
                sousMateriel.Accept(this);
            }
        }

        public void VisitSensor(ISensor capteur)
        {
            // Rien à faire ici : la mise à jour se fait dans VisitHardware.
        }

        public void VisitParameter(IParameter parametre)
        {
            // Rien à faire ici.
        }
    }
}
