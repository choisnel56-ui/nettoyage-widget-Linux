#!/bin/sh
# Désinstalle Widget Nettoyage installé avec install.sh (même utilisateur, ou sudo pour l'installation système).
set -eu

if [ "$(id -u)" -eq 0 ]; then
    dest=/opt/nettoyage-widget; bin=/usr/local/bin; apps=/usr/share/applications; icons=/usr/share/icons/hicolor
else
    data=${XDG_DATA_HOME:-$HOME/.local/share}
    dest=$data/nettoyage-widget; bin=$HOME/.local/bin; apps=$data/applications; icons=$data/icons/hicolor
fi

rm -rf "$dest"
rm -f "$bin/nettoyage-widget" "$apps/nettoyage-widget.desktop" \
      "$icons/256x256/apps/nettoyage-widget.png" "$icons/scalable/apps/nettoyage-widget.svg"
rm -f "${XDG_CONFIG_HOME:-$HOME/.config}/autostart/nettoyage-widget.desktop"
echo "Widget Nettoyage est désinstallé. Les réglages restent dans ~/.config/NettoyageWidget (à supprimer si vous le souhaitez)."
