#!/bin/sh
# Nettoyage des fichiers du système pour le Widget Nettoyage.
# Lancé par pkexec (le système demande le mot de passe administrateur).
# N'accepte que les noms de catégories ci-dessous ; aucun chemin n'est reçu de l'extérieur.
set -u
PATH=/usr/sbin:/usr/bin:/sbin:/bin
export LC_ALL=C

if [ "$(id -u)" -ne 0 ]; then
    echo "Ce script doit être lancé en administrateur (pkexec)." >&2
    exit 1
fi

status=0
for c in "$@"; do
    case "$c" in
        apt)
            # Paquets .deb déjà téléchargés, comme « apt-get clean ».
            if command -v apt-get >/dev/null 2>&1; then apt-get clean || status=1; fi
            ;;
        journal)
            # Fichiers archivés du journal systemd de plus de 7 jours.
            if command -v journalctl >/dev/null 2>&1; then journalctl --vacuum-time=7d >/dev/null 2>&1 || status=1; fi
            ;;
        logs)
            # Journaux déjà tournés (.gz, .xz, .old, .1, .2…) de plus de 7 jours, hors journal systemd.
            find /var/log -xdev -type f -mtime +7 ! -path '/var/log/journal/*' \
                \( -name '*.gz' -o -name '*.xz' -o -name '*.old' -o -name '*.[0-9]' \) -delete || status=1
            ;;
        *)
            echo "Catégorie inconnue : $c" >&2
            exit 2
            ;;
    esac
done
exit $status
