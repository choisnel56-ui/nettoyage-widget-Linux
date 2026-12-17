# Widget Nettoyage pour Linux

> Version Linux du [Widget Nettoyage](https://github.com/choisnel56-ui/nettoyage-widget) pour Windows, avec le même aspect. La page du widget Windows présente les deux versions.

Petit widget de bureau qui affiche l'espace libre des disques et la place prise par les fichiers inutiles, puis les supprime en un clic, après confirmation.

![Widget Nettoyage pour Linux](docs/nettoyage-linux.png)

## Fonctions

- **Disques** : espace libre de chaque disque monté (jusqu'à 4), avec une barre qui passe à l'ambre au-delà de 75 % d'occupation et au rose au-delà de 90 %.
- **Fichiers inutiles**, classés par catégorie, avec la taille de chacune et le total « À LIBÉRER ».
- **Nettoyer** : une fenêtre de confirmation liste ce qui va être supprimé. « Annuler » est le choix par défaut.
- Les catégories décochées restent décochées d'une fois sur l'autre.
- Nouvelle analyse toutes les 15 minutes, ou à la demande (flèche ronde).
- Bas du widget : date du dernier nettoyage et place libérée.
- Clic droit : analyser, premier plan, opacité, démarrage automatique à l'ouverture de session, réduire, quitter.
- Largeur réglable : tirez le bord droit du widget avec la souris (le texte garde sa taille). La largeur est retenue.

### Ce qui est supprimé

| Catégorie | Contenu | Mot de passe |
|---|---|---|
| Corbeille | Tout le contenu de la corbeille, y compris celle des disques externes. | non |
| Miniatures d'images | Aperçus des photos et vidéos (`~/.cache/thumbnails`), recréés à l'ouverture des dossiers. | non |
| Cache des applications | Fichiers de `~/.cache` qui n'ont pas servi depuis plus de 7 jours. | non |
| Paquets téléchargés (APT) | Paquets `.deb` déjà installés (`/var/cache/apt/archives`), comme `sudo apt-get clean`. | oui |
| Journal système ancien | Fichiers archivés du journal systemd de plus de 7 jours (`journalctl --vacuum-time=7d`). | oui |
| Anciens journaux | Journaux déjà archivés (`.gz`, `.xz`, `.old`, `.1`…) de plus de 7 jours dans `/var/log`. | oui |

Les catégories marquées d'un bouclier font partie du système : au moment du nettoyage, le système demande le mot de passe administrateur (fenêtre `pkexec`). Si vous refusez, ces fichiers ne sont pas touchés. Le widget ne suit jamais les liens symboliques et ne supprime rien en dehors de ces emplacements.

### Différences avec la version Windows

- Les catégories propres à Windows (cache de Windows Update, optimisation de distribution, rapports d'erreurs) sont remplacées par leurs équivalents sous Linux : paquets APT, journal systemd et anciens journaux.
- **Fichiers temporaires** : non repris. Sous Linux, `/tmp` est vidé à chaque démarrage.

## Prérequis

- Linux 64 bits (x86-64) avec un bureau graphique (GNOME, KDE Plasma, Xfce…).
- Pour les catégories du système : `pkexec` (paquet `pkexec` ou `policykit-1`, présent sur la plupart des bureaux).
- Rien d'autre à installer : le paquet contient sa propre version de .NET.

## Installation

### Paquet Debian / Ubuntu (recommandé)

1. Téléchargez `nettoyage-widget_x.y.z_amd64.deb` dans la page **Releases** du dépôt.
2. Si vous le souhaitez, vérifiez son empreinte SHA-256, indiquée dans la release :
   ```bash
   sha256sum nettoyage-widget_1.1.0_amd64.deb
   ```
3. Installez-le :
   ```bash
   sudo apt install ./nettoyage-widget_1.1.0_amd64.deb
   ```

« Widget Nettoyage » apparaît dans le menu des applications. Pour le désinstaller : `sudo apt remove nettoyage-widget`.

### Archive .tar.gz (toutes distributions)

```bash
sha256sum nettoyage-widget-1.1.0-linux-x64.tar.gz      # à comparer avec la release
tar xzf nettoyage-widget-1.1.0-linux-x64.tar.gz
cd nettoyage-widget-1.1.0-linux-x64
./install.sh            # pour vous seul, sans mot de passe
# ou : sudo ./install.sh  pour tous les utilisateurs
```

Pour le désinstaller : `./uninstall.sh` (ou `sudo ./uninstall.sh`).

## Utilisation

- Faites glisser le widget pour le déplacer. L'épingle le garde au premier plan, le tiret le réduit et la croix le ferme.
- Les réglages (position, catégories décochées, dernier nettoyage…) sont enregistrés dans `~/.config/NettoyageWidget/settings.json`.

| Commande | Effet |
|---|---|
| `nettoyage-widget --scan` | Affiche les disques et la taille de chaque catégorie dans le terminal, puis quitte. Rien n'est supprimé. |
| `nettoyage-widget --nettoyer corbeille,miniatures,cache` | Supprime **sans confirmation** les catégories indiquées (catégories de l'utilisateur seulement), puis affiche la place libérée. |
| `nettoyage-widget --capture <fichier.png>` | Enregistre une image du widget après l'analyse, puis quitte. |
| `nettoyage-widget --version` | Affiche la version. |

Sur un bureau **Wayland** (GNOME par défaut), le widget passe par XWayland : tout fonctionne, mais certains bureaux ignorent « toujours au premier plan » ou la position enregistrée.

## Compiler depuis les sources

Prérequis : le [SDK .NET 10](https://dotnet.microsoft.com/download) (sous Linux ou Windows) et Python 3 pour les paquets.

```bash
dotnet publish NettoyageWidget.csproj -c Release -r linux-x64 --self-contained -o publish/linux-x64 -p:DebugType=none -p:DebugSymbols=false
python3 packaging/build_packages.py publish/linux-x64 1.1.0 dist
```

Le script produit dans `dist/` le paquet `.deb`, l'archive `.tar.gz` et leurs empreintes SHA-256. Il n'a pas besoin de `dpkg-deb` et fonctionne aussi sous Windows.

## Technologies

- C# / .NET 10
- [Avalonia UI](https://avaloniaui.net/) pour l'interface (équivalent multiplateforme de WPF)
- `pkexec` (polkit) pour les suppressions qui demandent les droits d'administrateur, avec un script limité à trois actions fixes (`Scripts/nettoyage-admin.sh`)

## Licence

MIT : voir [LICENSE](LICENSE). Les composants tiers inclus dans les paquets sont listés dans [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
