# Bloc-notes-TDAH89
bloc note pour les tdha gratuit pour windows


Un tableau blanc tout simple pour Windows 10 et 11 : un seul fichier .exe, sans installation et sans compte.

## Télécharger

1. Ouvrir `Bloc-notes-TDAH-89.exe` dans la liste des fichiers, puis cliquer sur le bouton de téléchargement.
2. Lancer le programme. Windows peut afficher un avertissement, car il est signé avec un certificat personnel que Windows ne connaît pas : « Informations complémentaires », puis « Exécuter quand même ».

## Utilisation

- Double-clic sur le fond : écrire une note
- Double-clic sur une note : la modifier
- La date en haut à gauche d'une note est le jour où elle a été créée
- Glisser une note : la déplacer ; glisser son coin en bas à droite : l'agrandir
- Croix en haut à droite d'une note : la supprimer
- Bouton Dicter : ouvre la dictée de Windows (Windows + H) dans une note
- Bouton Dessiner : tracer à la souris dans la note sélectionnée, ou dans une nouvelle note si aucune ne l'est. Le dessin suit sa note
- Bouton Gomme : cliquer sur un trait, ou passer dessus en gardant le clic, pour l'effacer. Recliquer sur le bouton, ou Échap, pour revenir aux notes
- Carrés de couleur : choisir la couleur de la prochaine note, ou changer celle de la note sélectionnée
- Bouton Noms (ou clic droit sur une couleur) : donner un nom à chaque couleur, par exemple École, Maison ou Travail. Il s'affiche à côté de la date
- Bouton Tri date : ranger les notes, les plus récentes d'abord ; recliquer pour inverser
- Bouton Tri couleur : une ligne par couleur, les plus récentes d'abord. Les dessins suivent leur note
- Bouton Épingler : bloquer la fenêtre à sa place et à sa taille ; recliquer pour la libérer. Le programme se rouvre toujours là où il était
- Molette : zoomer ; glisser le fond : se déplacer
- Annuler ou Ctrl + Z : revenir en arrière

## Mise à jour

Le programme vérifie au démarrage s'il existe une version plus récente sur GitHub. Le bouton à droite de la barre l'installe et relance le programme. Les notes sont gardées. Seules les versions signées avec la clé INFANTINO sont acceptées.

## Où sont les notes

Dans `Documents\Bloc-notes TDAH 89`. L'enregistrement est automatique.

- `tableau.json` : le tableau
- `tableau-precedent.json` : la version d'avant, en secours
- `fenetre.json` : la place de la fenêtre

## Le connecteur Claude (facultatif)

Le bloc-notes marche très bien tout seul. Le connecteur sert à dire à Claude « ajoute dans mon bloc-notes » et à voir la note apparaître sur le tableau.

Il faut Windows, un compte Claude et l'application Claude pour ordinateur. Claude est réservé aux personnes de 18 ans et plus.

1. Ouvrir une fois le programme Bloc-notes TDAH 89.
2. Télécharger `Bloc-notes-TDAH-89.mcpb` depuis la liste des fichiers.
3. Double-cliquer dessus, puis cliquer sur « Installer » dans l'application Claude.

Le connecteur ajoute les notes, change leur couleur, les supprime et les lit, uniquement dans le dossier `Bloc-notes TDAH 89`. Il n'envoie rien sur Internet lui-même, mais les notes que Claude lit arrivent dans la conversation. Son code est dans le dossier `connecteur`.

## Ajouter des notes depuis un autre programme

Écrire du texte (UTF-8) dans `a-ajouter.txt`, dans le même dossier. Quand le programme est ouvert, le texte devient une note en quelques secondes. Une ligne vide sépare deux notes. C'est ce fichier que le connecteur utilise.

## Compiler

Lancer `compiler.bat`. Il utilise le compilateur C# déjà présent dans Windows.

Publier une version : augmenter le numéro dans `BlocNotes.cs`, compiler, puis faire glisser la clé `.pfx` sur `signer.bat`. Il signe le .exe et crée `maj.txt`. Envoyer les deux ensemble sur GitHub, jamais la clé.
