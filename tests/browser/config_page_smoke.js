// Browser smoke test of the plugin settings page (Configuration/configPage.html) with a mock ApiClient and Dashboard.
// Needs no Jellyfin server, only Playwright for Node and its Chromium:
//   node tests/browser/config_page_smoke.js   (with Playwright on NODE_PATH)
const { chromium } = require('playwright');
const fs = require('fs');
const pagePath = require('path').join(__dirname, '..', '..', 'src', 'Jellyfin.Plugin.SubtitleQuickEdit', 'Configuration', 'configPage.html');
const body = fs.readFileSync(pagePath, 'utf8').replace(/^[\s\S]*<body>/, '').replace(/<\/body>[\s\S]*$/, '');
const ORIGIN = 'http://sqe-fake.test';

// The mock server: settings, users and submissions. SUBS_ON in the query turns submissions on.
const mock = `
window.sent = [];
// jellyfin-web's createElement polyfill takes a type-extension string, not an options object (it calls toLowerCase).
const realCreate = document.createElement.bind(document);
document.createElement = function (tag, ext) { if (ext !== undefined) { ext.toLowerCase(); } return realCreate(tag); };
window.config = { AllowUserSubmissions: location.search.indexOf('on=1') >= 0, UserEdits: 'Off', UserEditUserIds: ['u2'],
  MaxPendingSubmissionsPerUser: 50, BackupMode: 'OriginalOnly', BackupKeepLastSaves: 5, BackupAutoDelete: false, BackupMaxAgeDays: 180,
  BackupAutoDeleteOriginals: false };
const edit = (i, oldText, newText) => ({ type: 'edit', cueIndex: i, cueStart: i * 1000, oldText: oldText, newText: newText, outcome: 'Pending' });
window.subs = [
  { id: 'a1', userName: 'testuser', itemId: 'i1', itemName: 'Show S01E01 Pilot', streamIndex: 2, streamLabel: 'eng', created: '2026-10-25T01:00:00Z',
    state: 'Pending', note: '<img src=x onerror="window.pwned=1">', edits: [edit(1, 'One', 'One fixed'), edit(2, 'Two', 'Two fixed')] },
  { id: 'b2', userName: 'other', itemId: 'i2', itemName: 'Movie', streamIndex: 3, created: '2026-10-25T00:00:00Z', state: 'Pending',
    edits: [{ type: 'add', clientId: 'c', startMs: 5000, endMs: 6000, text: 'New line', outcome: 'Pending' },
      { type: 'edit', cueIndex: 9, cueStart: 1467870, cueEnd: 2935717, oldText: 'No.', newText: 'No.', startMs: 1467870, endMs: 1468400, outcome: 'Pending' }] },
  { id: 'c3', userName: 'testuser', itemId: 'i1', itemName: 'Show S01E01 Pilot', streamIndex: 2, created: '2026-10-24T00:00:00Z', state: 'Pending',
    edits: [edit(4, 'Four', 'Four fixed')] },
];
window.copies = location.search.indexOf('copies=0') >= 0 ? [] : [
  { id: 'x1', itemId: 'i1', itemName: 'Show S01E01 Pilot', sourceStreamIndex: 2, fileName: 'Pilot.en.srt', streamIndex: 5, exists: true,
    edited: true, replaced: false, userId: 'u2', userName: '<b>testuser</b>', created: '2026-10-25T02:00:00Z' },
  { id: 'x2', itemId: 'i1', itemName: 'Show S01E01 Pilot', sourceStreamIndex: -1, fileName: 'Pilot.pl.srt', streamIndex: 6, exists: true,
    edited: false, replaced: false, userId: 'u1', userName: 'admin', created: '2026-10-29T20:00:00Z' },
];
window.backups = location.search.indexOf('backups=0') >= 0 ? [] : [
  { key: 'i1_aaaaaaaa.srt', itemId: 'i1', itemName: 'Show S01E01 Pilot', fileName: 'Pilot.en.srt', streamIndex: 3, restorable: true, currentHash: 'h1',
    backups: [
      { name: 'i1_3_aaaaaaaa_20261201T100000000Z_save.srt', kind: 'Save', created: '2026-12-01T10:00:00Z', size: 2048, sameAsCurrent: false },
      { name: 'i1_3_aaaaaaaa_20261101T100000000Z_original.srt', kind: 'Original', created: '2026-11-01T10:00:00Z', size: 512, sameAsCurrent: true },
    ] },
  { key: 'i9_bbbbbbbb.srt', itemId: 'i9', itemName: null, fileName: null, streamIndex: null, restorable: false, note: 'The item is no longer in the library.',
    currentHash: null, backups: [{ name: 'i9_2_bbbbbbbb_20261001T100000000Z_deleted.srt', kind: 'Deleted', created: '2026-10-01T10:00:00Z', size: 3000000, sameAsCurrent: false }] },
];
function copy(x) { return JSON.parse(JSON.stringify(x)); }
window.Dashboard = { showLoadingMsg() {}, hideLoadingMsg() {}, processPluginConfigurationUpdateResult() { window.savedOk = true; } };
window.ApiClient = {
  getPluginConfiguration: () => Promise.resolve(copy(window.config)),
  updatePluginConfiguration: (id, c) => { window.config = copy(c); return Promise.resolve({}); },
  getUsers: () => Promise.resolve([{ Id: 'u1', Name: 'testadmin', Policy: { IsAdministrator: true } },
    { Id: 'u2', Name: 'testuser', Policy: { IsAdministrator: false } }, { Id: 'u3', Name: 'limiteduser', Policy: { IsAdministrator: false } }]),
  getUrl: (p, params) => p + (params ? '?' + new URLSearchParams(params) : ''),
  getJSON: (u) => {
    if (u === 'SubtitleQuickEdit/Extracted') { return Promise.resolve(copy(window.copies)); }
    if (u === 'SubtitleQuickEdit/Backups') { return Promise.resolve(copy(window.backups)); }
    const status = new URLSearchParams(u.split('?')[1] || '').get('status');
    return Promise.resolve(copy(window.subs.filter((s) => (status === 'pending') === (s.state === 'Pending'))));
  },
  ajax: (o) => {
    if (/Backups\\//.test(o.url)) {
      window.sent.push({ url: o.url, type: o.type, body: o.data ? JSON.parse(o.data) : null });
      if (o.type === 'GET') { return Promise.resolve({ blob: () => Promise.resolve(new Blob(['1\\n00:00:01,000 --> 00:00:02,000\\nHi\\n'])) }); }
      if (o.type === 'DELETE') { return Promise.resolve(); }
      const g = window.backups[0]; g.currentHash = 'h2';
      g.backups.unshift({ name: 'i1_3_aaaaaaaa_20261223T100000000Z_restore.srt', kind: 'RestorePoint', created: '2026-12-23T10:00:00Z', size: 2100, sameAsCurrent: false });
      g.backups.forEach((x) => { x.sameAsCurrent = o.url.indexOf(x.name) >= 0; });
      return Promise.resolve({ hash: 'h2', restored: true });
    }
    if (o.type === 'DELETE') { window.sent.push({ url: o.url, type: 'DELETE' }); window.copies = []; return Promise.resolve({ fileName: 'Pilot.en.srt', backedUp: true }); }
    const b = JSON.parse(o.data); window.sent.push({ url: o.url, body: b });
    const m = /Submissions\\/(\\w+)\\/(Approve|Reject)$/.exec(o.url); const s = window.subs.find((x) => x.id === m[1]);
    if (m[2] === 'Reject') { s.state = 'Rejected'; s.reason = b.reason; s.decidedBy = 'testadmin'; return Promise.resolve(copy(s)); }
    if (s.id === 'c3') { s.edits[0].outcome = 'Conflict'; s.edits[0].message = 'The line changed.'; return Promise.resolve({ submission: copy(s), applied: false }); }
    s.state = b.edits ? 'PartlyApproved' : 'Approved';
    s.edits.forEach((e, i) => { e.outcome = !b.edits || b.edits.indexOf(i) >= 0 ? 'Applied' : 'NotChosen'; });
    return Promise.resolve({ submission: copy(s), applied: true, hash: 'h' });
  },
};
`;
const html = '<html><head><meta charset="utf-8"></head><body><script>' + mock + '</script>' + body +
  '<script>document.querySelector("#SubtitleQuickEditConfigPage").dispatchEvent(new Event("pageshow"));</script></body></html>';

(async () => {
  const b = await chromium.launch();
  const logs = [];
  const checks = {};
  async function open(query) {
    const p = await b.newPage();
    await p.route(ORIGIN + '/**', (route) => route.fulfill({ status: 200, contentType: 'text/html', body: html }));
    p.on('console', (m) => logs.push(m.type() + ': ' + m.text()));
    p.on('pageerror', (e) => logs.push('pageerror: ' + e.message));
    await p.goto(ORIGIN + '/web/config.html' + query);
    await p.waitForSelector('#SqeReviewList .sqe-sub, #SqeReviewEmpty:not([hidden])', { timeout: 5000 });
    return p;
  }

  // Submissions off: the list shows, but nothing can be decided.
  let p = await open('');
  checks['user list hidden while user edits are Off'] = await p.$eval('#UserEditUsers', (e) => e.hidden);
  await p.selectOption('#UserEdits', 'SelectedUsers');
  const users = await p.$$eval('.sqe-user-edit', (e) => e.map((x) => x.getAttribute('data-user-id') + ':' + x.checked));
  checks['Selected users lists the non-admins, with the saved ones ticked'] = !(await p.$eval('#UserEditUsers', (e) => e.hidden)) &&
    users.join() === 'u2:true,u3:false';
  await p.click('.sqe-user-edit[data-user-id="u3"]');
  await p.click('#SubtitleQuickEditConfigForm button[type=submit]');
  await p.waitForFunction(() => window.savedOk === true, null, { timeout: 3000 });
  const saved = await p.evaluate(() => window.config);
  checks['Save stores the mode and the ticked users'] = saved.UserEdits === 'SelectedUsers' && saved.UserEditUserIds.join() === 'u2,u3';
  checks['submissions off: the pending ones are listed with the off notice and no buttons'] =
    (await p.$$('#SqeReviewList .sqe-sub')).length === 3 && !(await p.$eval('#SqeReviewOff', (e) => e.hidden)) && !(await p.$('.sqe-approve'));
  checks['a note is shown as text, never as HTML'] = (await p.evaluate(() => !window.pwned && !document.querySelector('#SqeReviewList img'))) &&
    (await p.$eval('.sqe-sub-note', (e) => e.textContent)).indexOf('<img') >= 0;
  await p.close();

  // Submissions on: approve some, approve all, conflicts, reject.
  p = await open('?on=1');
  checks['the title counts the waiting submissions'] = (await p.$eval('#SqeReviewTitle', (e) => e.textContent)) === 'Submissions (3 waiting)';
  checks['each submission shows its item, stream, user, and changes'] =
    (await p.$eval('[data-submission-id="a1"]', (e) => e.textContent)).indexOf('Show S01E01 Pilot · eng') >= 0 &&
    (await p.$eval('[data-submission-id="a1"]', (e) => e.textContent)).indexOf('testuser') >= 0 &&
    (await p.$$('[data-submission-id="a1"] .sqe-pick')).length === 2;
  checks['a change of times shows the old and new times, and no text when the text stays'] =
    (await p.$$eval('[data-submission-id="b2"] .sqe-sub-change', (e) => e[1].textContent)) ===
    'Line 9 · 00:24:27,870Times 00:24:27,870 → 00:48:55,717Times 00:24:27,870 → 00:24:28,400';
  await p.click('[data-submission-id="a1"] .sqe-pick[data-index="1"]');
  await p.click('[data-submission-id="a1"] .sqe-approve');
  await p.waitForSelector('[data-submission-id="a1"] .sqe-sub-result:not([hidden])');
  let last = await p.evaluate(() => window.sent[window.sent.length - 1]);
  checks['Approve selected sends only the ticked changes'] = last.url.endsWith('/a1/Approve') && JSON.stringify(last.body.edits) === '[0]';
  checks['a partly approved submission shows its outcomes and loses its buttons'] =
    (await p.$eval('[data-submission-id="a1"] .sqe-sub-result', (e) => e.textContent)).indexOf('Partly approved') === 0 &&
    (await p.$$eval('[data-submission-id="a1"] .sqe-outcome', (e) => e.map((x) => x.textContent))).join() === 'applied,not chosen' &&
    !(await p.$('[data-submission-id="a1"] .sqe-approve'));
  await p.click('[data-submission-id="b2"] .sqe-approve');
  await p.waitForSelector('[data-submission-id="b2"] .sqe-sub-result:not([hidden])');
  last = await p.evaluate(() => window.sent[window.sent.length - 1]);
  checks['Approve with everything ticked sends edits null (all)'] = last.body.edits === null &&
    (await p.$eval('[data-submission-id="b2"] .sqe-sub-result', (e) => e.textContent)).indexOf('Approved') === 0;
  await p.click('[data-submission-id="c3"] .sqe-approve');
  await p.waitForSelector('[data-submission-id="c3"] .sqe-sub-result:not([hidden])');
  checks['when nothing fits, the conflicts show and the submission stays decidable'] =
    (await p.$eval('[data-submission-id="c3"] .sqe-sub-result', (e) => e.textContent)).indexOf('Nothing was written') === 0 &&
    (await p.$eval('[data-submission-id="c3"] .sqe-outcome', (e) => e.textContent)) === 'conflict: The line changed.' &&
    Boolean(await p.$('[data-submission-id="c3"] .sqe-reject'));
  await p.fill('[data-submission-id="c3"] .sqe-reason', 'Already fixed');
  await p.click('[data-submission-id="c3"] .sqe-reject');
  await p.waitForFunction(() => document.querySelector('[data-submission-id="c3"] .sqe-sub-result').textContent === 'Rejected.');
  last = await p.evaluate(() => window.sent[window.sent.length - 1]);
  checks['Reject sends the reason and the count drops to none'] = last.url.endsWith('/c3/Reject') && last.body.reason === 'Already fixed' &&
    (await p.$eval('#SqeReviewTitle', (e) => e.textContent)) === 'Submissions';
  await p.selectOption('#SqeReviewStatus', 'decided');
  await p.waitForFunction(() => document.querySelectorAll('#SqeReviewList .sqe-sub').length === 3);
  checks['Decided lists the three decided ones, without buttons'] = !(await p.$('.sqe-approve')) &&
    (await p.$eval('[data-submission-id="c3"]', (e) => e.textContent)).indexOf('Reason: Already fixed') >= 0;
  await p.close();

  // 6c: the editable copies made from subtitle tracks inside videos, with Delete.
  p = await open('');
  await p.waitForSelector('#SqeExtractedList .sqe-copy', { timeout: 5000 });
  checks['copies: each copy shows its item, file, who made it (as text) and whether it was edited'] =
    (await p.$eval('[data-extracted-id="x1"]', (e) => e.textContent)).indexOf('Pilot.en.srt') >= 0 &&
    (await p.$eval('[data-extracted-id="x1"] .sqe-sub-meta', (e) => e.textContent)).indexOf('<b>testuser</b>') === 0 &&
    (await p.$eval('[data-extracted-id="x1"] .sqe-sub-meta', (e) => e.textContent)).indexOf('edited since') >= 0 &&
    !(await p.$('[data-extracted-id="x1"] b'));
  checks['copies: a copy and a new track say which they are'] =
    (await p.$eval('[data-extracted-id="x1"] .sqe-sub-meta', (e) => e.textContent)).indexOf('a copy of a track inside the video') >= 0 &&
    (await p.$eval('[data-extracted-id="x2"] .sqe-sub-meta', (e) => e.textContent)).indexOf('a new track') >= 0;
  await p.click('[data-extracted-id="x1"] .sqe-delete-copy');
  checks['copies: Delete asks for a second click'] = (await p.evaluate(() => window.sent.length)) === 0 &&
    (await p.$eval('[data-extracted-id="x1"] .sqe-delete-copy', (e) => e.textContent)) === 'Click again to delete';
  await p.click('[data-extracted-id="x1"] .sqe-delete-copy');
  await p.waitForFunction(() => document.querySelector('[data-extracted-id="x1"] .sqe-sub-result').textContent.indexOf('Deleted') === 0);
  last = await p.evaluate(() => window.sent[window.sent.length - 1]);
  checks['copies: Delete sends one DELETE for that copy and says it is in the backups'] = last.type === 'DELETE' &&
    last.url === 'SubtitleQuickEdit/Extracted/x1' && !(await p.$('[data-extracted-id="x1"] .sqe-delete-copy'));
  await p.close();
  p = await open('?copies=0');
  await p.waitForSelector('#SqeExtractedEmpty:not([hidden])', { timeout: 5000 }).catch(() => null);
  checks['copies: with none, the list says so'] = !(await p.$eval('#SqeExtractedEmpty', (e) => e.hidden)) && !(await p.$('.sqe-copy'));
  await p.close();

  // Backups: settings for automatic removal, the list grouped by subtitle, Restore, Download and Delete.
  p = await open('');
  await p.waitForSelector('#SqeBackupsList .sqe-backup-group', { timeout: 5000 });
  checks['backups: automatic removal is off and its options hidden'] = !(await p.$eval('#BackupAutoDelete', (e) => e.checked)) &&
    (await p.$eval('#SqeAutoDeleteOptions', (e) => e.hidden));
  await p.click('#BackupAutoDelete');
  checks['backups: turning it on shows the days (180) and originals stay unticked'] = !(await p.$eval('#SqeAutoDeleteOptions', (e) => e.hidden)) &&
    (await p.$eval('#BackupMaxAgeDays', (e) => e.value)) === '180' && !(await p.$eval('#BackupAutoDeleteOriginals', (e) => e.checked));
  await p.fill('#BackupMaxAgeDays', '30');
  await p.evaluate(() => { window.savedOk = false; });
  await p.click('#SubtitleQuickEditConfigForm button[type=submit]');
  await p.waitForFunction(() => window.savedOk === true, null, { timeout: 3000 });
  const bc = await p.evaluate(() => window.config);
  checks['backups: Save stores automatic removal and the days'] = bc.BackupAutoDelete === true && bc.BackupMaxAgeDays === 30 && bc.BackupAutoDeleteOriginals === false;
  checks['backups: one box per subtitle, title counts all backups'] = (await p.$$('#SqeBackupsList .sqe-backup-group')).length === 2 &&
    (await p.$eval('#SqeBackupsTitle', (e) => e.textContent)) === 'Backups (3)';
  const g1 = '[data-group="i1_aaaaaaaa.srt"]';
  checks['backups: a box names the item and file, and lists kinds with size'] =
    (await p.$eval(g1 + ' summary', (e) => e.textContent)).indexOf('Show S01E01 Pilot · Pilot.en.srt') === 0 &&
    (await p.$eval(g1 + ' summary', (e) => e.textContent)).indexOf('2 backups') >= 0 &&
    (await p.$$eval(g1 + ' .sqe-backup-what', (e) => e.map((x) => x.textContent))).join('|').indexOf('Original, from before the first edit') >= 0 &&
    (await p.$eval(g1 + ' .sqe-backup-what', (e) => e.textContent)).indexOf('2 KB') >= 0;
  checks['backups: the copy that matches the file has no Restore'] =
    !(await p.$('[data-backup="i1_3_aaaaaaaa_20261101T100000000Z_original.srt"] .sqe-restore')) &&
    (await p.$eval('[data-backup="i1_3_aaaaaaaa_20261101T100000000Z_original.srt"]', (e) => e.textContent)).indexOf('Same as the file now') >= 0;
  checks['backups: a subtitle that is gone says why and offers only Download and Delete'] =
    (await p.$eval('[data-group="i9_bbbbbbbb.srt"]', (e) => e.textContent)).indexOf('The item is no longer in the library. You can still download them.') >= 0 &&
    !(await p.$('[data-group="i9_bbbbbbbb.srt"] .sqe-restore')) && Boolean(await p.$('[data-group="i9_bbbbbbbb.srt"] .sqe-download')) &&
    (await p.$eval('[data-group="i9_bbbbbbbb.srt"] .sqe-where', (e) => e.textContent)).indexOf('2.9 MB') >= 0;
  await p.fill('#SqeBackupFilter', 'pilot');
  checks['backups: the filter hides boxes that do not match'] = !(await p.$eval(g1, (e) => e.hidden)) && (await p.$eval('[data-group="i9_bbbbbbbb.srt"]', (e) => e.hidden));
  await p.fill('#SqeBackupFilter', '');
  await p.click(g1 + ' summary');
  const save = '[data-backup="i1_3_aaaaaaaa_20261201T100000000Z_save.srt"]';
  const before = await p.evaluate(() => window.sent.length);
  await p.click(save + ' .sqe-restore');
  checks['backups: Restore asks for a second click'] = (await p.evaluate(() => window.sent.length)) === before &&
    (await p.$eval(save + ' .sqe-restore', (e) => e.textContent)) === 'Click again to restore';
  await p.click(save + ' .sqe-restore');
  await p.waitForFunction(() => document.querySelectorAll('[data-group="i1_aaaaaaaa.srt"] .sqe-backup').length === 3, null, { timeout: 3000 });
  last = await p.evaluate(() => window.sent[window.sent.length - 1]);
  checks['backups: Restore posts that backup with the hash from the list'] = last.url === 'SubtitleQuickEdit/Backups/i1_3_aaaaaaaa_20261201T100000000Z_save.srt/Restore' &&
    last.body.baseHash === 'h1';
  checks['backups: after a restore the list reloads, the box stays open with the message and the new restore point shows'] =
    (await p.$eval(g1, (e) => e.open)) && (await p.$eval(g1 + ' .sqe-sub-result', (e) => e.textContent)).indexOf('Restored Pilot.en.srt') === 0 &&
    Boolean(await p.$('[data-backup="i1_3_aaaaaaaa_20261223T100000000Z_restore.srt"] .sqe-restore')) && !(await p.$(save + ' .sqe-restore'));
  await p.click(save + ' .sqe-download');
  await p.waitForFunction(() => window.sent[window.sent.length - 1].type === 'GET', null, { timeout: 3000 });
  checks['backups: Download fetches that backup'] = (await p.evaluate(() => window.sent[window.sent.length - 1].url)) === 'SubtitleQuickEdit/Backups/i1_3_aaaaaaaa_20261201T100000000Z_save.srt';
  await p.click('[data-group="i9_bbbbbbbb.srt"] summary');
  await p.click('[data-group="i9_bbbbbbbb.srt"] .sqe-delete-backup');
  await p.click('[data-group="i9_bbbbbbbb.srt"] .sqe-delete-backup');
  await p.waitForFunction(() => !document.querySelector('[data-backup="i9_2_bbbbbbbb_20261001T100000000Z_deleted.srt"]'), null, { timeout: 3000 });
  last = await p.evaluate(() => window.sent[window.sent.length - 1]);
  checks['backups: Delete (two clicks) sends DELETE for that backup and removes the row'] = last.type === 'DELETE' &&
    last.url === 'SubtitleQuickEdit/Backups/i9_2_bbbbbbbb_20261001T100000000Z_deleted.srt' &&
    (await p.$eval('[data-group="i9_bbbbbbbb.srt"] .sqe-sub-result', (e) => e.textContent)).indexOf('Deleted the backup') === 0;
  await p.close();
  p = await open('?backups=0&copies=0');
  await p.waitForSelector('#SqeBackupsEmpty:not([hidden])', { timeout: 5000 }).catch(() => null);
  checks['backups: with none, the list says so and there is no filter'] = !(await p.$eval('#SqeBackupsEmpty', (e) => e.hidden)) &&
    (await p.$eval('#SqeBackupFilter', (e) => e.hidden));
  await p.close();

  checks['no errors in the console'] = logs.every((l) => !/^(error|pageerror)/.test(l));
  Object.keys(checks).forEach((k) => console.log((checks[k] ? 'PASS ' : 'FAIL ') + k));
  if (!Object.values(checks).every(Boolean)) {
    console.log(JSON.stringify(logs, null, 1));
    process.exitCode = 1;
  }

  await b.close();
})().catch((e) => { console.error('FAIL', e.message.split('\n')[0]); process.exit(1); });
