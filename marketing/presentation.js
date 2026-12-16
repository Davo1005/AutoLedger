"use strict";

const copy = {
  en: {
    audience: "For independent dealers and importers", headline: "What did this car actually earn?",
    intro: "Follow a used car from purchase to sale. Trace a repair in drams back to its dollar cost, then see how much of the sale is still unpaid.",
    start: "Start the 14-day local pilot", resume: "Open my pilot worksheet", offline: "Offline worksheet · One fictional vehicle · No account required",
    stock: "Sample stock record", ledger: "Cost to sale", purchase: "Purchase", shipping: "Shipping", repairs: "Repairs",
    rate: "400,000 AMD ÷ 400 AMD/USD · DEMO-FX · 1 Dec 2026", cost: "Landed cost", sale: "Completed sale", margin: "Gross profit", worked: "Worked example in USD, before other expenses.",
    evaluate: "What to test with your team", evaluateCopy: "Ask your bookkeeper to reproduce the cost and your sales manager to identify the outstanding balance. The local worksheet demonstrates the arithmetic. The project QA record tracks acceptance of the application workflow, including reopening a saved vehicle and completing a sale.",
    qa: "Application acceptance record", pricing: "Pricing to discuss", priceCopy: "Monthly hypotheses: Starter $39, Pro $89, Multi-branch $149. One-time onboarding estimate: $200–600. Your review can end on day 14 without a purchase.", terms: "Pricing assumptions",
    pilot: "Your local pilot worksheet", dayOne: "Day 1 · Recalculate the landed cost independently. Trace the repair to its dated rate.",
    mid: "Days 2–13 · Try a partial receipt. Compare the unpaid balance with the gross profit. Use an accepted test build for the application checks.",
    end: "Day 14 · Compare your results, choose an outcome and save your worksheet CSV.", dates: "Day 1 / day 14",
    received: "Payment received (USD)", due: "Still due (USD)", invalid: "Enter a payment from 0 to 18,000 USD, with up to two decimal places.",
    decision: "Worksheet review outcome", choose: "Select an outcome", match: "Figures reconciled", retry: "Recheck a difference", stop: "End the evaluation",
    finish: "Record review", export: "Download worksheet CSV", guide: "Pilot checklist and application steps (English)",
    need: "Choose the outcome of your review first.", saved: "Review recorded locally", exported: "Worksheet CSV prepared.", volatile: "Browser storage is unavailable. Download the CSV to keep this worksheet."
  },
  hy: {
    audience: "Անկախ դիլերների և ներմուծողների համար", headline: "Որքա՞ն շահույթ բերեց այս մեքենան։",
    intro: "Հետևեք մեքենային՝ գնումից մինչև վաճառք։ Տեսեք, թե դրամով վճարված նորոգումը քանի դոլար ավելացրեց ինքնարժեքին, և վաճառքի գումարից որքանն է դեռ չվճարված։",
    start: "Սկսել տեղական 14-օրյա փորձը", resume: "Բացել իմ փորձաթերթը", offline: "Անցանց փորձաթերթ · Մեկ հորինված մեքենա · Առանց հաշիվ բացելու",
    stock: "Փորձնական մեքենա", ledger: "Գնումից մինչև վաճառք", purchase: "Գնում", shipping: "Տեղափոխում", repairs: "Նորոգում",
    rate: "400 000 դրամ ÷ 400 դրամ/դոլար · DEMO-FX · 1 դեկ․ 2026", cost: "Ամբողջական ինքնարժեք", sale: "Ավարտված վաճառք", margin: "Համախառն շահույթ", worked: "Հաշվարկը դոլարով է՝ մինչև մյուս ծախսերը։",
    evaluate: "Ինչ ստուգել թիմով", evaluateCopy: "Հաշվապահին խնդրեք վերահաշվել ինքնարժեքը, իսկ վաճառքի ղեկավարին՝ գտնել չվճարված մնացորդը։ Տեղական փորձաթերթով կարելի է ստուգել թվաբանությունը։ Ծրագրում մեքենայի քարտի վերաբացման և վաճառքի ստուգման արդյունքները գրանցվում են QA-ի մատյանում։",
    qa: "Ծրագրի ընդունման գրառում", pricing: "Քննարկվող գներ", priceCopy: "Ամսական գնային վարկածներ՝ Starter $39, Pro $89, Multi-branch $149։ Սկզբնական կարգավորման միանվագ գնահատականը $200–600 է։ Փորձը կարող եք ավարտել 14-րդ օրը՝ առանց գնում կատարելու։", terms: "Գնային հաշվարկի հիմքը",
    pilot: "Ձեր տեղական փորձաթերթը", dayOne: "Օր 1 · Ինքնուրույն հաշվեք ինքնարժեքը։ Նորոգման համար գտեք կիրառված փոխարժեքն ու ամսաթիվը։",
    mid: "Օրեր 2–13 · Փոխեք ստացված վճարման գումարը։ Համեմատեք չվճարված մնացորդն ու համախառն շահույթը։ Ծրագրի քայլերը փորձեք ընդունված փորձնական տարբերակով։",
    end: "Օր 14 · Համադրեք արդյունքները, նշեք որոշումը և ներբեռնեք փորձաթերթի CSV-ն։", dates: "Առաջին օր / 14-րդ օր",
    received: "Ստացված վճարում (USD)", due: "Չվճարված մնացորդ (USD)", invalid: "Նշեք 0-ից 18 000 դոլար՝ ստորակետից հետո առավելագույնը երկու նիշով։",
    decision: "Փորձաթերթի ստուգման արդյունք", choose: "Ընտրեք արդյունքը", match: "Թվերը համընկան", retry: "Կրկին ստուգել տարբերությունը", stop: "Ավարտել փորձը",
    finish: "Գրանցել արդյունքը", export: "Ներբեռնել փորձաթերթի CSV-ն", guide: "Փորձի ստուգաթերթ և ծրագրի քայլեր (անգլերեն)",
    need: "Նախ ընտրեք ստուգման արդյունքը։", saved: "Արդյունքը գրանցված է տեղում", exported: "Փորձաթերթի CSV-ն պատրաստ է։", volatile: "Դիտարկիչը չի պահպանում փորձաթերթը։ Ներբեռնեք CSV-ն՝ օրինակը պահելու համար։"
  },
  ru: {
    audience: "Для независимых дилеров и импортёров", headline: "Сколько принесла эта машина?",
    intro: "Проследите путь от закупки до продажи. Узнайте, сколько ремонт в драмах добавил к себестоимости в долларах и какую часть цены покупатель ещё не оплатил.",
    start: "Начать локальный пилот на 14 дней", resume: "Открыть мой пилотный лист", offline: "Без интернета · Одна вымышленная машина · Без регистрации",
    stock: "Учебная машина", ledger: "От закупки до продажи", purchase: "Покупка", shipping: "Доставка", repairs: "Ремонт",
    rate: "400 000 драмов ÷ 400 драмов/долл. · DEMO-FX · 1 дек. 2026", cost: "Полная себестоимость", sale: "Завершённая продажа", margin: "Валовая прибыль", worked: "Пример в долларах США, до прочих расходов.",
    evaluate: "Что проверить вместе", evaluateCopy: "Попросите бухгалтера пересчитать себестоимость, а руководителя продаж — назвать остаток долга. Локальный лист позволяет проверить расчёт. Результаты проверки приложения, включая повторное открытие карточки и продажу, фиксирует QA.",
    qa: "Проверка приложения", pricing: "Цены для обсуждения", priceCopy: "Ценовые гипотезы в месяц: Starter $39, Pro $89, Multi-branch $149. Разовая настройка оценивается в $200–600. На 14-й день оценку можно завершить без покупки.", terms: "Основания расчёта",
    pilot: "Ваш локальный пилотный лист", dayOne: "День 1 · Самостоятельно посчитайте себестоимость. Найдите дату и курс для ремонта.",
    mid: "Дни 2–13 · Измените сумму частичной оплаты. Сравните остаток долга с валовой прибылью. Шаги в приложении проверьте на принятой тестовой сборке.",
    end: "День 14 · Сверьте результаты, выберите исход и сохраните лист в CSV.", dates: "Первый день / день 14",
    received: "Получено (USD)", due: "Остаток долга (USD)", invalid: "Введите сумму от 0 до 18 000 долларов с точностью до двух знаков.",
    decision: "Результат сверки", choose: "Выберите результат", match: "Цифры совпали", retry: "Перепроверить расхождение", stop: "Завершить оценку",
    finish: "Записать результат", export: "Скачать пилотный лист в CSV", guide: "Памятка и шаги в приложении (на английском)",
    need: "Сначала выберите результат сверки.", saved: "Результат сохранён локально", exported: "CSV пилотного листа готов.", volatile: "Хранилище браузера недоступно. Чтобы сохранить лист, скачайте CSV."
  }
};

const stock = "AL-DEMO-001";
const amounts = { purchase: 1200000, shipping: 250000, repairs: 400000 * 100 / 400, sale: 1800000 };
amounts.landed = amounts.purchase + amounts.shipping + amounts.repairs;
amounts.profit = amounts.sale - amounts.landed;
const storageKey = "autoledger.sample-pilot.v1";
const outcomes = ["reconciled", "retry", "stop"];
const byId = id => document.getElementById(id);
function isoDay(date) {
  return [date.getFullYear(), String(date.getMonth() + 1).padStart(2, "0"), String(date.getDate()).padStart(2, "0")].join("-");
}
function localDate(day) { return new Date(day + "T12:00:00"); }
function validDate(day) { return typeof day === "string" && /^\d{4}-\d{2}-\d{2}$/.test(day) && isoDay(localDate(day)) === day; }
function lastDay(day) {
  const date = localDate(day);
  date.setDate(date.getDate() + 13);
  return isoDay(date);
}
function validReceipt(cents) { return Number.isSafeInteger(cents) && cents >= 0 && cents <= amounts.sale; }
function readSaved() {
  try {
    const value = JSON.parse(localStorage.getItem(storageKey));
    if (value && validDate(value.start) && validReceipt(value.received) &&
        (value.outcome === "" || outcomes.includes(value.outcome)) &&
        (value.review === "" || validDate(value.review))) return value;
  } catch { /* A local file may be opened with browser storage disabled. */ }
  return null;
}
let pilot = readSaved();
let storageAvailable = true;
let language = "en";
function save() {
  try { localStorage.setItem(storageKey, JSON.stringify(pilot)); storageAvailable = true; }
  catch { storageAvailable = false; }
}
function money(cents) {
  const places = cents % 100 === 0 ? 0 : 2;
  return new Intl.NumberFormat(language, {style:"currency",currency:"USD",minimumFractionDigits:places,maximumFractionDigits:places}).format(cents / 100);
}
function formatDay(day) { return new Intl.DateTimeFormat(language, {dateStyle:"medium"}).format(localDate(day)); }
function status(message = "") {
  byId("status").textContent = [message, pilot?.review ? copy[language].saved + " · " + formatDay(pilot.review) : "", storageAvailable ? "" : copy[language].volatile].filter(Boolean).join(" ");
}
function updateBalance() {
  const field = byId("received");
  const raw = field.value;
  const valid = /^\d+(\.\d{1,2})?$/.test(raw) && field.validity.valid;
  const cents = valid ? Math.round(Number(raw) * 100) : NaN;
  const accepted = validReceipt(cents);
  field.setAttribute("aria-invalid", String(!accepted));
  byId("due").textContent = accepted ? money(amounts.sale - cents) : "—";
  byId("receipt-error").textContent = accepted ? "" : copy[language].invalid;
  byId("export").disabled = byId("finish").disabled = !accepted;
  return accepted ? cents : null;
}
function render() {
  const hash = location.hash.slice(1);
  language = Object.hasOwn(copy, hash) ? hash : "en";
  document.documentElement.lang = language;
  const t = copy[language];
  document.title = "AutoLedger · " + t.ledger;
  document.querySelectorAll("[data-copy]").forEach(el => { el.textContent = t[el.dataset.copy]; });
  document.querySelectorAll("[data-amount]").forEach(el => { el.textContent = money(amounts[el.dataset.amount]); });
  document.querySelectorAll("nav a").forEach(el => {
    if (el.hash === "#" + language) el.setAttribute("aria-current", "true");
    else el.removeAttribute("aria-current");
  });
  byId("start").textContent = pilot ? t.resume : t.start;
  byId("pilot").hidden = !pilot;
  if (!pilot) return;
  byId("dates").textContent = t.dates + " · " + formatDay(pilot.start) + " — " + formatDay(lastDay(pilot.start));
  byId("received").value = String(pilot.received / 100);
  byId("decision").value = pilot.outcome;
  updateBalance();
  status();
}
byId("start").addEventListener("click", () => {
  if (!pilot) { pilot = {start:isoDay(new Date()), received:600000, outcome:"", review:""}; save(); }
  render();
  byId("pilot-title").focus();
});
byId("received").addEventListener("input", () => {
  const cents = updateBalance();
  if (cents === null) return;
  pilot.received = cents;
  pilot.outcome = pilot.review = "";
  byId("decision").value = "";
  save();
  status();
});
byId("decision").addEventListener("change", () => {
  pilot.outcome = pilot.review = "";
  save();
  status();
});
byId("finish").addEventListener("click", () => {
  if (!outcomes.includes(byId("decision").value)) {
    status(copy[language].need);
    byId("decision").focus();
    return;
  }
  pilot.outcome = byId("decision").value;
  pilot.review = isoDay(new Date());
  save();
  status();
});
byId("export").addEventListener("click", () => {
  if (updateBalance() === null) return;
  const rows = [
    ["scope","stock","start_date","day_14","repair_amd","amd_per_usd","rate_date","rate_source","purchase_usd","shipping_usd","repair_usd","landed_usd","sale_usd","gross_profit_usd","cash_received_usd","receivable_usd","worksheet_outcome","review_date"],
    ["synthetic_local_worksheet",stock,pilot.start,lastDay(pilot.start),400000,400,"2026-12-01","DEMO-FX",
      ...[amounts.purchase,amounts.shipping,amounts.repairs,amounts.landed,amounts.sale,amounts.profit,pilot.received,amounts.sale-pilot.received].map(c => (c / 100).toFixed(2)),
      pilot.outcome,pilot.review]
  ];
  const url = URL.createObjectURL(new Blob([rows.map(row => row.join(",")).join("\r\n") + "\r\n"], {type:"text/csv;charset=utf-8"}));
  const link = document.createElement("a");
  link.href = url;
  link.download = stock + "-worksheet.csv";
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
  status(copy[language].exported);
});
window.addEventListener("hashchange", render);
render();
