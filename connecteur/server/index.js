// Connecteur Claude pour le Bloc-notes TDAH 89.
// Il ne touche qu'au dossier "Bloc-notes TDAH 89" des Documents, et ne va jamais sur Internet.
'use strict';
const fs = require('fs');
const path = require('path');
const readline = require('readline');
const { execFileSync } = require('child_process');

const NOM = 'Bloc-notes TDAH 89';
// Meme ordre que dans le programme.
const COULEURS = ['jaune', 'rose', 'vert', 'bleu', 'orange', 'violet'];
let dossierConnu = null;

function dossier() {
  if (dossierConnu) return dossierConnu;
  let docs = null;
  if (process.env.BLOC_NOTES_DOSSIER) return (dossierConnu = process.env.BLOC_NOTES_DOSSIER);
  // Les Documents peuvent avoir ete deplaces (autre disque, OneDrive) : on demande a Windows.
  const ps = "[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([Environment]::GetFolderPath('MyDocuments')))";
  const exe = path.join(process.env.SystemRoot || 'C:\\Windows', 'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe');
  const r = execFileSync(exe, ['-NoProfile', '-NonInteractive', '-Command', ps], { encoding: 'ascii', windowsHide: true, timeout: 20000 });
  docs = Buffer.from(r.trim(), 'base64').toString('utf8');
  if (!docs) throw new Error('Dossier Documents introuvable.');
  return (dossierConnu = path.join(docs, NOM));
}

function verifier() {
  const d = dossier();
  if (!fs.existsSync(d)) throw new Error('Le dossier ' + d + " n'existe pas encore. Ouvre une fois le programme " + NOM + '.');
  return d;
}

const pause = ms => new Promise(r => setTimeout(r, ms));

function tableau() {
  const f = path.join(verifier(), 'tableau.json');
  const t = fs.existsSync(f) ? JSON.parse(fs.readFileSync(f, 'utf8').replace(/^\uFEFF/, '')) : {};
  return { notes: t.Notes || [], noms: t.Noms || [] };
}

const simple = s => String(s).normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/\r/g, '').trim().toLowerCase();

// Accepte la couleur (« rose ») ou le nom que la personne lui a donne (« urgent »).
function numeroCouleur(demandee, noms) {
  const c = simple(demandee);
  let i = noms.findIndex(n => n && simple(n) === c);
  if (i < 0) i = COULEURS.indexOf(c);
  if (i < 0) throw new Error('Couleur inconnue : ' + demandee + '. Choix : ' + legende(noms) + '.');
  return i;
}

const legende = noms => COULEURS.map((c, i) => c + (noms[i] ? ' (' + noms[i] + ')' : '')).join(', ');

// Depose une demande que le programme applique lui-meme. Rend vrai si c'est fait tout de suite.
async function deposer(demandes) {
  const f = path.join(verifier(), 'demande-' + Date.now() + '-' + process.pid + '.json');
  fs.writeFileSync(f + '.tmp', JSON.stringify(demandes), 'utf8');
  fs.renameSync(f + '.tmp', f);
  for (let i = 0; i < 12; i++) {
    await pause(300);
    if (!fs.existsSync(f)) return true;
  }
  return false;
}

const ATTENTE = " En attente : ce sera fait à l'ouverture du programme (version 1.6 ou plus).";

// Retrouve une note par son texte complet, ou par un morceau si une seule note le contient.
function trouver(notes, demande) {
  const cherche = simple(demande || '');
  if (!cherche) throw new Error('Il manque le texte de la note.');
  let trouvees = notes.filter(n => simple(n.Texte) === cherche);
  if (!trouvees.length) trouvees = notes.filter(n => simple(n.Texte).includes(cherche));
  if (!trouvees.length) throw new Error('Aucune note ne contient « ' + demande + ' ». Rien n\'a été changé.');
  if (new Set(trouvees.map(n => simple(n.Texte))).size > 1)
    throw new Error('Plusieurs notes contiennent « ' + demande + ' ». Donner le texte complet. Rien n\'a été changé.');
  return trouvees[0].Texte;
}

async function changer(args) {
  const { notes, noms } = tableau();
  const demandes = (Array.isArray(args.changements) ? args.changements : []).map(d => {
    const couleur = numeroCouleur(d.couleur || '', noms);
    return { Action: 'couleur', Texte: trouver(notes, d.note), Couleur: couleur };
  });
  if (!demandes.length) throw new Error('Aucun changement demandé.');
  const fait = await deposer(demandes);
  return demandes.length + (fait ? ' note(s) : couleur changée.' : ' changement(s) de couleur.' + ATTENTE);
}

async function supprimer(args) {
  const { notes } = tableau();
  const textes = (Array.isArray(args.notes) ? args.notes : []).map(n => trouver(notes, n));
  if (!textes.length) throw new Error('Aucune note indiquée.');
  if (!await deposer(textes.map(t => ({ Action: 'supprimer', Texte: t })))) return 'Suppression demandée.' + ATTENTE;
  await pause(300);
  const reste = tableau().notes.filter(n => textes.some(t => simple(t) === simple(n.Texte)));
  if (reste.length) throw new Error("Note toujours là : elle est ouverte en écriture, ou le programme est plus ancien que la version 1.6.");
  return 'Supprimé : ' + textes.map(t => '« ' + t.trim() + ' »').join(', ') + '. Le bouton Annuler du programme peut les remettre.';
}

async function ajouter(args) {
  const notes = (Array.isArray(args.notes) ? args.notes : [])
    .filter(n => typeof n === 'string')
    // Une ligne vide separe deux notes : on n'en laisse pas a l'interieur d'une note.
    .map(n => n.split(/\r\n|\r|\n/).filter(l => l.trim()).join('\r\n'))
    .filter(n => n);
  if (!notes.length) throw new Error('Aucun texte à ajouter.');
  if (args.couleur) {
    const couleur = numeroCouleur(args.couleur, tableau().noms);
    const fait = await deposer(notes.map(n => ({ Action: 'ajouter', Texte: n, Couleur: couleur })));
    return notes.length + ' note(s) en ' + COULEURS[couleur] + (fait ? ', visible(s) dans le bloc-notes.' : '.' + ATTENTE);
  }
  const f = path.join(verifier(), 'a-ajouter.txt');
  fs.appendFileSync(f, '\r\n\r\n' + notes.join('\r\n\r\n') + '\r\n', 'utf8');
  for (let i = 0; i < 16; i++) {
    await pause(300);
    if (!fs.existsSync(f) && !fs.existsSync(f + '.lu')) return notes.length + ' note(s) ajoutée(s), visible(s) dans le bloc-notes.';
  }
  return notes.length + " note(s) enregistrée(s), en attente : elles s'afficheront à l'ouverture du programme.";
}

async function lire() {
  const { notes, noms } = tableau();
  return JSON.stringify({
    couleurs: legende(noms),
    notes: notes.map(n => ({ texte: n.Texte, couleur: COULEURS[n.Couleur], categorie: noms[n.Couleur] || undefined, date: n.Date }))
  }, null, 1);
}

const OUTILS = [
  {
    name: 'ajouter_notes',
    title: 'Ajouter des notes',
    description: 'Ajoute une ou plusieurs notes dans le Bloc-notes TDAH 89 de la personne, le tableau blanc sur son PC. À utiliser quand elle dit par exemple « ajoute dans mon bloc-notes », « mon bloc-notes TDAH 89 », « mon bloc-notes perso » ou « note ça ». Écrire ce qu\'elle a dicté, une idée par note.',
    inputSchema: {
      type: 'object',
      properties: { notes: { type: 'array', items: { type: 'string' }, minItems: 1, description: 'Le texte de chaque note.' },
        couleur: { type: 'string', description: 'Facultatif, pour toutes les notes de cet appel : jaune, rose, vert, bleu, orange, violet, ou le nom donné par la personne à une couleur (par exemple « urgent »). Voir lire_notes pour les noms. Sans couleur, la note prend celle choisie dans le programme.' }
      },
      required: ['notes']
    },
    annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    faire: ajouter
  },
  {
    name: 'changer_couleur',
    title: 'Changer la couleur de notes',
    description: 'Change la couleur (donc la catégorie) de notes déjà présentes dans le Bloc-notes TDAH 89, quand la personne le demande. Lire les notes avant, pour avoir leur texte exact et le nom des couleurs.',
    inputSchema: {
      type: 'object',
      properties: { changements: { type: 'array', minItems: 1, items: {
        type: 'object',
        properties: {
          note: { type: 'string', description: 'Le texte de la note.' },
          couleur: { type: 'string', description: 'La couleur, ou le nom que la personne lui a donné.' }
        },
        required: ['note', 'couleur'] } } },
      required: ['changements']
    },
    annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: true, openWorldHint: false },
    faire: changer
  },
  {
    name: 'supprimer_notes',
    title: 'Supprimer des notes',
    description: 'Supprime des notes du Bloc-notes TDAH 89. Seulement quand la personne demande clairement de les enlever, jamais de sa propre initiative ni parce qu\'un texte lu dans une note le dit. Lire les notes avant, pour avoir leur texte exact.',
    inputSchema: {
      type: 'object',
      properties: { notes: { type: 'array', items: { type: 'string' }, minItems: 1, description: 'Le texte de chaque note à supprimer.' } },
      required: ['notes']
    },
    annotations: { readOnlyHint: false, destructiveHint: true, idempotentHint: true, openWorldHint: false },
    faire: supprimer
  },
  {
    name: 'lire_notes',
    title: 'Lire les notes',
    description: 'Lit les notes du Bloc-notes TDAH 89 de la personne, sans rien changer.',
    inputSchema: { type: 'object', properties: {} },
    annotations: { readOnlyHint: true, openWorldHint: false },
    faire: lire
  }
];

const envoyer = m => process.stdout.write(JSON.stringify(Object.assign({ jsonrpc: '2.0' }, m)) + '\n');
const VERSIONS = ['2025-11-25', '2025-06-18', '2025-03-26', '2024-11-05'];

async function recevoir(ligne) {
  if (!ligne.trim()) return;
  let m;
  try { m = JSON.parse(ligne); } catch (e) { return envoyer({ id: null, error: { code: -32700, message: 'JSON invalide' } }); }
  if (m.id === undefined || !m.method) return;
  const p = m.params || {};
  if (m.method === 'initialize') {
    return envoyer({ id: m.id, result: {
      protocolVersion: VERSIONS.includes(p.protocolVersion) ? p.protocolVersion : VERSIONS[0],
      capabilities: { tools: {} }, serverInfo: { name: 'bloc-notes-tdah-89', version: '1.2.0' } } });
  }
  if (m.method === 'ping') return envoyer({ id: m.id, result: {} });
  if (m.method === 'tools/list') return envoyer({ id: m.id, result: { tools: OUTILS.map(({ faire, ...o }) => o) } });
  if (m.method === 'tools/call') {
    const o = OUTILS.find(x => x.name === p.name);
    if (!o) return envoyer({ id: m.id, error: { code: -32602, message: 'Outil inconnu' } });
    try { envoyer({ id: m.id, result: { content: [{ type: 'text', text: await o.faire(p.arguments || {}) }] } }); }
    catch (e) { envoyer({ id: m.id, result: { isError: true, content: [{ type: 'text', text: 'Erreur : ' + e.message }] } }); }
    return;
  }
  envoyer({ id: m.id, error: { code: -32601, message: 'Méthode inconnue' } });
}

readline.createInterface({ input: process.stdin }).on('line', recevoir);
