# Moniteur PC — projet de départ en C#

Une petite application Windows (WPF, .NET 8, C#) qui affiche en direct,
toutes les secondes :

- **CPU** : utilisation en % et température en °C
- **GPU** : utilisation en % et température en °C
- **RAM** : mémoire utilisée / totale en Go, et utilisation en %
- **Graphique** : courbes de l'utilisation CPU (bleue) et GPU (orange)
  sur les 60 dernières secondes, mises à jour toutes les secondes.
  Aucun paquet supplémentaire n'est nécessaire : le dessin se fait
  avec un `Canvas` et des `Polyline` WPF.

Si un capteur est absent sur ton PC, la valeur affiche « — » au lieu de
faire planter l'application.

## Prérequis

- Windows 10 ou 11
- [Visual Studio 2022](https://visualstudio.microsoft.com/fr/) avec la charge
  de travail **Développement desktop .NET** (elle inclut le SDK .NET 8)
- Une connexion Internet la première fois, pour télécharger le paquet NuGet

## Ouvrir et lancer le projet

1. Ouvre Visual Studio.
2. Choisis **Ouvrir un projet ou une solution** puis sélectionne le fichier
   `MoniteurPC.csproj` de ce dossier.
3. Laisse Visual Studio restaurer le paquet NuGet `LibreHardwareMonitorLib`
   (version 0.9.6, dernière version stable vérifiée sur NuGet).
   Si la restauration ne se lance pas seule : clic droit sur la solution →
   **Restaurer les packages NuGet**.
4. Lance avec **F5** (ou le bouton ▶ Démarrer).

## Lancer en administrateur (recommandé)

Certains capteurs, surtout les températures, ne sont visibles que si
l'application tourne en administrateur.

Dans Visual Studio : clic droit sur le projet **MoniteurPC** →
**Déboguer** → **Démarrer une nouvelle instance** ne suffit pas.
Le plus simple : compile le projet (Ctrl+Maj+B), puis va dans
`bin\Debug\net8.0-windows\`, fais un clic droit sur `MoniteurPC.exe` →
**Exécuter en tant qu'administrateur**.

Sans administrateur, l'application fonctionne quand même, mais plus de
valeurs risquent d'afficher « — ».

## Que fait chaque fichier ?

| Fichier | Rôle |
|---|---|
| `MoniteurPC.csproj` | Décrit le projet : .NET 8, Windows, WPF activé, et le paquet NuGet `LibreHardwareMonitorLib` 0.9.6. |
| `App.xaml` / `App.xaml.cs` | Point d'entrée de l'application. `App.xaml` dit que la première fenêtre à ouvrir est `MainWindow`. |
| `MainWindow.xaml` | L'interface : le titre « Moniteur PC », les trois groupes CPU / GPU / RAM, et les zones de texte qui affichent les valeurs. |
| `MainWindow.xaml.cs` | Toute la logique : ouvrir les capteurs, les relire toutes les secondes avec un `DispatcherTimer`, chercher les bons capteurs, mettre les textes à jour, et tout fermer proprement à la fermeture de la fenêtre. |
| `README.md` | Ce fichier. |

## Comment fonctionne le graphique ?

1. **`MainWindow.xaml`** : un `Canvas` de 460 × 120 pixels contient deux
   `Polyline` vides, `CourbeCpu` (bleue) et `CourbeGpu` (orange), plus
   un trait de repère à 50 %.
2. **`MainWindow.xaml.cs`** : deux `Queue<float>` (`_historiqueCpu` et
   `_historiqueGpu`) gardent les 60 dernières valeurs, une par seconde.
   Quand la file dépasse 60 valeurs, la plus ancienne est retirée
   (`Dequeue`), donc la courbe glisse vers la gauche.
3. À chaque seconde, `MettreAJourValeurs()` appelle `AjouterPoint()`
   puis `DessinerCourbe()` : chaque valeur devient un `Point` — en
   abscisse le temps, en ordonnée le pourcentage (0 % en bas, 100 % en
   haut, car l'axe Y est inversé en WPF). Si un capteur est absent
   ce coup-ci, la dernière valeur est répétée au lieu de tomber à 0 %.

## Comment lire le code (par où commencer ?)

1. **Lis `MainWindow.xaml`** : chaque valeur affichée a un nom, par exemple
   `TxtCpuUtilisation`. C'est ce nom que le code utilise pour changer le texte.
2. **Lis le constructeur de `MainWindow.xaml.cs`** : il crée l'objet
   `Computer`, active CPU / GPU / RAM, l'ouvre, fait une première mise à
   jour, puis démarre la minuterie d'une seconde.
3. **Lis `MettreAJourValeurs()`** : c'est le cœur. Elle relit les capteurs,
   récupère charge et température du CPU, du GPU et de la RAM, puis met à
   jour les textes. Chaque valeur absente devient « — ».
4. **Lis `TrouverCapteur()`** : c'est la petite fonction qui cherche un
   capteur par type de matériel, type de capteur et partie de nom.
5. **Lis `VisiteurMiseAJour`** : c'est le visiteur standard de
   LibreHardwareMonitor, qui demande à chaque composant de relire ses capteurs.
6. **Lis `AjouterPoint()` et `DessinerCourbe()`** : c'est le graphique.
   Une file de 60 valeurs, transformée en points sur le `Canvas`.

## Limites des capteurs (à connaître)

- Les températures CPU et GPU **dépendent du matériel et des pilotes** :
  certains PC, surtout les portables, n'exposent pas la température du CPU
  ou du GPU, ou seulement une partie des capteurs.
- La température du GPU dépend aussi du pilote graphique installé.
- La RAM utilisée est calculée à partir des capteurs « Used Memory » et
  « Available Memory » ; si l'un des deux est absent, seule la valeur
  disponible est affichée.
- Un « — » n'est pas un bug : il veut dire « capteur non trouvé sur ce PC ».
  Lance l'application en administrateur avant de conclure qu'un capteur
  manque vraiment.

## Idées pour la suite

- Ajouter le disque (utilisation, température) et le réseau (débit).
- Colorer les valeurs en orange puis en rouge quand la température dépasse
  un seuil, par exemple 80 °C.
- Ajouter un bouton pour choisir l'intervalle de mise à jour (1 s, 2 s, 5 s).
- Enregistrer les valeurs dans un fichier pour voir l'évolution sur une journée.
- Passer l'interface en mode sombre.
