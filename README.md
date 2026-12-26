# Bloc-notes-TDAH89
bloc note pour les tdha gratuit pour windows


Un tableau blanc tout simple pour Windows 10 et 11 : un seul fichier .exe, sans installation et sans compte.

## Télécharger

1. Ouvrir `Bloc-notes-TDAH-89.exe` dans la liste des fichiers, puis cliquer sur le bouton de téléchargement.
2. Lancer le programme. Windows peut afficher un avertissement, car il n'est pas signé : « Informations complémentaires », puis « Exécuter quand même ».

## Utilisation

- Double-clic sur le fond : écrire une note
- Double-clic sur une note : la modifier
- Glisser une note : la déplacer ; glisser son coin en bas à droite : l'agrandir
- Croix en haut à droite d'une note : la supprimer
- Bouton Dicter : ouvre la dictée de Windows (Windows + H) dans une note
- Bouton Dessiner : tracer à la souris
- Molette : zoomer ; glisser le fond : se déplacer
- Annuler ou Ctrl + Z : revenir en arrière

## Où sont les notes

Dans `Documents\Bloc-notes TDAH 89`. L'enregistrement est automatique.

- `tableau.json` : le tableau
- `tableau-precedent.json` : la version d'avant, en secours

## Ajouter des notes depuis un autre programme

Écrire du texte (UTF-8) dans `a-ajouter.txt`, dans le même dossier. Quand le programme est ouvert, le texte devient une note en quelques secondes. Une ligne vide sépare deux notes. C'est par là que Claude peut écrire sur le tableau quand il a accès au dossier.

## Compiler

Lancer `compiler.bat`. Il utilise le compilateur C# déjà présent dans Windows.
