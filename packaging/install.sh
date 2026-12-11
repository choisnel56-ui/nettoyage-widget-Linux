#!/bin/sh
# Installe Widget Nettoyage à partir de l'archive .tar.gz.
#   ./install.sh          installation pour l'utilisateur courant (sans mot de passe)
#   sudo ./install.sh     installation pour tous les utilisateurs
set -eu

here=$(cd "$(dirname "$0")" && pwd)

if [ "$(id -u)" -eq 0 ]; then
    dest=/opt/nettoyage-widget
    bin=/usr/local/bin
    apps=/usr/share/applications
    icons=/usr/share/icons/hicolor
else
    data=${XDG_DATA_HOME:-$HOME/.local/share}
    dest=$data/nettoyage-widget
    bin=$HOME/.local/bin
    apps=$data/applications
    icons=$data/icons/hicolor
fi

echo "Installation dans $dest"
rm -rf "$dest"
mkdir -p "$dest" "$bin" "$apps" "$icons/256x256/apps" "$icons/scalable/apps"
cp -R "$here/app/." "$dest/"
chmod 755 "$dest/nettoyage-widget"
ln -sf "$dest/nettoyage-widget" "$bin/nettoyage-widget"

cp "$here/nettoyage-widget.png" "$icons/256x256/apps/nettoyage-widget.png"
cp "$here/nettoyage-widget.svg" "$icons/scalable/apps/nettoyage-widget.svg"
# Chemin complet : ~/.local/bin n'est pas toujours dans le PATH du menu des applications.
sed "s|^Exec=.*|Exec=$dest/nettoyage-widget|" "$here/nettoyage-widget.desktop" > "$apps/nettoyage-widget.desktop"

command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q "$apps" || true
command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q -t "$icons" || true

echo "Terminé. « Widget Nettoyage » est dans le menu des applications."
case ":$PATH:" in
    *":$bin:"*) echo "Commande : nettoyage-widget" ;;
    *) echo "Commande : $bin/nettoyage-widget (ou simplement « nettoyage-widget » après la prochaine ouverture de session)" ;;
esac
