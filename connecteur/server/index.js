// Connecteur Claude pour le Bloc-notes TDAH 89.
// Il ne touche qu'au dossier "Bloc-notes TDAH 89" des Documents, et ne va jamais sur Internet.
'use strict';
const fs = require('fs');
const path = require('path');
const readline = require('readline');
const { execFileSync } = require('child_process');

const NOM = 'Bloc-notes TDAH 89';
const COULEURS = ['jaune', 'rose', 'vert', 'bleu'];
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

async function ajouter(args) {
  const notes = (Array.isArray(args.notes) ? args.notes : [])
    .filter(n => typeof n === 'string')
    // Une ligne vide separe deux notes : on n'en laisse pas a l'interieur d'une note.
    .map(n => n.split(/\r\n|\r|\n/).filter(l => l.trim()).join('\r\n'))
    .filter(n => n);
  if (!notes.length) throw new Error('Aucun texte à ajouter.');
  const f = path.join(verifier(), 'a-ajouter.txt');
  fs.appendFileSync(f, '\r\n\r\n' + notes.join('\r\n\r\n') + '\r\n', 'utf8');
  for (let i = 0; i < 16; i++) {
    await pause(300);
    if (!fs.existsSync(f) && !fs.existsSync(f + '.lu')) return notes.length + ' note(s) ajoutée(s), visible(s) dans le bloc-notes.';
  }
  return notes.length + " note(s) enregistrée(s), en attente : elles s'afficheront à l'ouverture du programme.";
}

async function lire() {
  const f = path.join(verifier(), 'tableau.json');
  let notes = [];
  if (fs.existsSync(f)) notes = JSON.parse(fs.readFileSync(f, 'utf8').replace(/^\uFEFF/, '')).Notes || [];
  if (!notes.length) return 'Le bloc-notes est vide.';
  return JSON.stringify(notes.map(n => ({ texte: n.Texte, couleur: COULEURS[n.Couleur] })), null, 1);
}

const OUTILS = [
  {
    name: 'ajouter_notes',
    title: 'Ajouter des notes',
    description: 'Ajoute une ou plusieurs notes dans le Bloc-notes TDAH 89 de la personne, le tableau blanc sur son PC. À utiliser quand elle dit par exemple « ajoute dans mon bloc-notes », « mon bloc-notes TDAH 89 », « mon bloc-notes perso » ou « note ça ». Écrire ce qu\'elle a dicté, une idée par note.',
    inputSchema: {
      type: 'object',
      properties: { notes: { type: 'array', items: { type: 'string' }, minItems: 1, description: 'Le texte de chaque note.' } },
      required: ['notes']
    },
    annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    faire: ajouter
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
      capabilities: { tools: {} }, serverInfo: { name: 'bloc-notes-tdah-89', version: '1.0.0' } } });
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
