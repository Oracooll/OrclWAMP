'use strict';

const screens = [
  {
    key: 'Scanner',
    en: ['Scanner', 'Select your applications'],
    bg: ['Скенер', 'Избери приложенията си']
  },
  {
    key: 'Wizard',
    en: ['Migration', 'Plan your move', 'The seven-step assistant starts with the apps you chose in the scanner. Add Windows preferences, app settings and personal folders, then review the destination and space needed.', 'Press Ctrl+N to start the assistant. Your original selection stays in the scanner.'],
    bg: ['Миграция', 'Планирай преместването', 'Помощникът започва с избора ти от скенера. В седем стъпки можеш да добавиш настройки на Windows, конфигурации на приложения и лични папки и да провериш нужното място.', 'Стартирай помощника с Ctrl+N. Първоначалният ти избор се запазва в скенера.']
  },
  {
    key: 'Package',
    en: ['Package', 'Review the app list', 'Check the names, package IDs and versions in the New package tab. Switch back to Scanner to make changes. The list updates when you return.', 'Carry the entire package folder to the new computer, including OrclWAMP.exe and the manifest.'],
    bg: ['Пакет', 'Прегледай приложенията', 'В таба „Нов пакет“ провери имената, идентификаторите и версиите. Направи промени в скенера и се върни в таба, за да видиш обновения списък.', 'Пренеси цялата папка с пакета, включително OrclWAMP.exe и файла с описанието на пакета.']
  },
  {
    key: 'IntegrityWindow',
    en: ['Protection', 'Make an encrypted copy', 'Protect an entire migration package with a password and save it as an .owa archive. Extract the archive on your new PC before you restore it.', 'Keep the original private. Store your password separately because it cannot be recovered.'],
    bg: ['Защита', 'Създай шифровано копие', 'Защити целия пакет с парола и го запази като архив .owa. Извлечи архива на новия компютър, преди да започнеш възстановяването.', 'Ограничи достъпа до оригинала. Пази паролата отделно, защото не може да бъде възстановена.']
  },
  {
    key: 'BackupWindow',
    en: ['Backups', 'Go back to an earlier version', 'Back up a folder daily, weekly or monthly. Compare two versions and extract files to a separate folder. Only new content is copied on subsequent runs.', 'Folder backups are unencrypted. Use a private destination and leave OrclWAMP.exe in place for scheduled runs.'],
    bg: ['Архиви', 'Върни предишна версия', 'Архивирай папка всеки ден, всяка седмица или всеки месец. Сравни две версии и извлечи файловете в отделна папка. При следващото архивиране се копира само новото съдържание.', 'Тези архиви не са шифровани. Избери защитена папка и не мести OrclWAMP.exe след задаване на графика.']
  },
  {
    key: 'ScheduleDialog',
    en: ['Updates', 'Schedule weekly updates', 'Search for apps, install or remove them with WinGet and check available updates with Ctrl+U. Set a weekday and time, exclude individual apps and choose whether to include runtimes.', 'The scheduled task runs while you are signed in. If the computer was asleep, Windows can catch up later.'],
    bg: ['Обновления', 'Задай седмичен график', 'Търси, инсталирай или премахвай приложения чрез WinGet. Провери за обновления с Ctrl+U. Избери ден и час, изключи отделни приложения и реши дали да включиш средите за изпълнение.', 'Задачата се изпълнява, когато си влязъл в профила си. Ако компютърът е бил в заспиване, Windows може да я изпълни по-късно.']
  },
  {
    key: 'Diagnostics',
    en: ['Diagnostics', 'Check your PC before moving', 'Check WinGet and its sources. Export version and status information to JSON, CSV, HTML or a ZIP file containing all three reports.', 'Local logs stay separate from the report. Review them before sharing.'],
    bg: ['Диагностика', 'Провери компютъра преди преместването', 'Провери WinGet и източниците му. Експортирай информация за версиите и състоянието в JSON, CSV, HTML или ZIP с трите отчета.', 'Локалните журнали са отделни от отчета. Прегледай ги, преди да ги споделиш.']
  }
];

const byId = id => document.getElementById(id);
const all = selector => document.querySelectorAll(selector);
const viewer = byId('viewer');
const stage = byId('stage');
const translations = Array.from(all('[data-bg]'), node => [node, node.textContent]);
const labels = Array.from(all('[data-label]'), node => [node, node.getAttribute('aria-label')]);
const systemTheme = matchMedia('(prefers-color-scheme: dark)');
let mode = systemTheme.matches ? 'Dark' : 'Light';
try {
  const saved = localStorage.getItem('orclwamp.theme');
  if (['Light', 'Dark'].includes(saved)) mode = saved;
} catch { /* Local storage can be disabled. */ }

let lang = navigator.language.startsWith('bg') ? 'bg' : 'en';
let feature = 1;
let slide = 0;
const file = index => screens[index].key + '-' + mode + '-' + lang + '.png';

function loadPreview(link, index) {
  const anchor = byId(link);
  const img = anchor.querySelector('img');
  const src = file(index);
  anchor.href = src;
  if (img.getAttribute('src') !== src) img.src = src;
  const theme = lang === 'bg' ? (mode === 'Dark' ? 'тъмна тема' : 'светла тема') : mode + ' theme';
  img.alt = screens[index][lang][1] + ' · ' + theme;
}

function select(index) {
  feature = index;
  const [, title, description, note] = screens[index][lang];
  loadPreview('zoom', index);
  byId('heading').textContent = title;
  byId('desc').textContent = description;
  byId('detail').textContent = note;
  all('#tabs button').forEach((tab, i) => tab.setAttribute('aria-pressed', i + 1 === index));
}

function showSlide(index) {
  slide = (index + screens.length) % screens.length;
  const title = screens[slide][lang][1];
  byId('screen-title').textContent = (slide + 1) + ' / ' + screens.length + '   ·   ' + title;
  byId('large').alt = title;
  byId('large').src = byId('original').href = file(slide);
  stage.classList.remove('full');
  byId('magnify').setAttribute('aria-pressed', 'false');
  stage.scrollTo(0, 0);
  stage.tabIndex = 0;
}

function setMode(next) {
  mode = next;
  document.documentElement.dataset.theme = mode.toLowerCase();
  all('[data-mode]').forEach(button => button.setAttribute('aria-pressed', button.dataset.mode === mode));
  loadPreview('overview', 0);
  select(feature);
  if (viewer.open) showSlide(slide);
}

function render() {
  const bg = lang === 'bg';
  document.documentElement.lang = lang;
  document.title = bg ? 'OrclWAMP 1.7.000 · Преместване на нов компютър с Windows' : 'OrclWAMP 1.7.000 · Move to a new Windows PC';
  for (const [node, en] of translations) node.textContent = bg ? node.dataset.bg : en;
  for (const [node, en] of labels) node.setAttribute('aria-label', bg ? node.dataset.label : en);
  byId('original').title = byId('original').getAttribute('aria-label');
  byId('manual').href = 'https://github.com/Oracooll/OrclWAMP#' + (bg ? 'български' : 'readme');
  all('[data-route]').forEach(a => a.href = '#' + lang + (a.dataset.route === 'top' ? '' : '/' + a.dataset.route));
  all('#tabs button').forEach((tab, i) => tab.textContent = screens[i + 1][lang][0]);
  setMode(mode);
}

function menuState(open) {
  byId('menu').setAttribute('aria-expanded', open);
  byId('navlinks').classList.toggle('open', open);
}

function readRoute() {
  const [code, section] = location.hash.slice(1).split('/');
  const localized = code === 'bg' || code === 'en';
  if (localized) lang = code;
  const target = localized ? section : code;
  menuState(false);
  render();
  if (location.hash) byId(['guide','features','faq'].includes(target) ? target : 'top').scrollIntoView();
}

screens.slice(1).forEach((screen, i) => {
  const button = document.createElement('button');
  button.addEventListener('click', () => select(i + 1));
  byId('tabs').appendChild(button);
});
all('[data-mode]').forEach(button => button.addEventListener('click', () => {
  setMode(button.dataset.mode);
  try { localStorage.setItem('orclwamp.theme', mode); } catch { /* Optional preference. */ }
}));
byId('lang').onclick = () => {
  lang = lang === 'bg' ? 'en' : 'bg';
  const target = location.hash.split('/').pop().replace('#', '');
  history.replaceState(null, '', '#' + lang + (['guide','features','faq'].includes(target) ? '/' + target : ''));
  render();
};
byId('menu').onclick = () => menuState(byId('menu').getAttribute('aria-expanded') !== 'true');
all('[data-route]').forEach(link => link.addEventListener('click', () => {
  menuState(false);
  if (link.hash === location.hash) byId(link.dataset.route).scrollIntoView();
}));
document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && byId('navlinks').classList.contains('open')) {
    menuState(false);
    byId('menu').focus();
  }
});
window.addEventListener('hashchange', readRoute);
readRoute();

function openViewer(index) {
  showSlide(index);
  viewer.showModal();
}
all('.preview').forEach(link => link.addEventListener('click', event => {
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || !viewer.showModal) return;
  event.preventDefault();
  openViewer(link.id === 'overview' ? 0 : feature);
}));
byId('prev').onclick = () => showSlide(slide - 1);
byId('next').onclick = () => showSlide(slide + 1);
byId('dismiss').onclick = () => viewer.close();
function toggleZoom(x = 0.5, y = 0.5) {
  if (stage.classList.toggle('full')) {
    stage.scrollTo(x * stage.scrollWidth - stage.clientWidth / 2, y * stage.scrollHeight - stage.clientHeight / 2);
  } else {
    stage.scrollTo(0, 0);
  }
  byId('magnify').setAttribute('aria-pressed', stage.classList.contains('full'));
}
byId('large').onclick = event => {
  const box = event.target.getBoundingClientRect();
  const width = Math.min(box.width, box.height * 1525 / 930);
  toggleZoom((event.clientX - box.left - (box.width - width) / 2) / width, (event.clientY - box.top) / box.height);
};
byId('magnify').onclick = () => toggleZoom();
viewer.addEventListener('click', event => {
  if (event.target === viewer) viewer.close();
});
viewer.addEventListener('keydown', event => {
  if (stage.classList.contains('full')) return;
  if (event.key === 'ArrowRight') showSlide(slide + 1);
  if (event.key === 'ArrowLeft') showSlide(slide - 1);
});
all('[data-enlarge]').forEach(button => button.onclick = () => byId(button.dataset.enlarge).click());
