import {ApiError} from "./api";
import {translations, type Labels, type Lang} from "./copy";

const problemLabels: Record<string, keyof Labels> = {
  invalid_credentials: "credentials", authentication_required: "sessionRequired",
  forbidden: "denied", vehicle_not_found: "missing", vehicle_already_sold: "duplicate",
  reservation_active: "reservationActive", invalid_amount: "invalidAmount",
  exchange_rate_missing: "rateHelp", csrf_invalid: "csrf", rate_limited: "limited",
  invalid_stock_id:"stockFormat", record_exists:"exists", unsupported_purchase_currency:"purchaseCurrency",
  invalid_exchange_rate:"invalidRate", invalid_exchange_rate_input:"invalidRate",
  invalid_expense:"invalid", invalid_expense_reference:"invalid", expense_request_reused:"conflict",
  payment_outside_balance:"paymentLimit", payment_request_required:"invalid", payment_request_reused:"conflict",
  origin_forbidden:"denied", unsupported_language:"invalid", invalid_page_limit:"invalid",
  invalid_request:"invalid", not_found:"missing", method_not_allowed:"denied", conflict:"conflict",
  request_too_large:"invalid", unsupported_media_type:"invalid", server_error:"error", request_failed:"error"
};

export function problemLabel(reason: unknown): keyof Labels {
  if (!(reason instanceof ApiError)) return "error";
  if (reason.code && Object.hasOwn(problemLabels, reason.code)) return problemLabels[reason.code];
  if (reason.status === 409 && reason.message === "This vehicle has already been sold.") return "duplicate";
  if (reason.status === 400 && reason.message === "Record the AMD rate for the selected date first.") return "rateHelp";
  const byStatus: Record<number, keyof Labels> = {
    0:"offline", 400:"invalid", 401:"sessionRequired", 403:"denied",
    404:"missing", 409:"conflict", 422:"invalid", 429:"limited"
  };
  return byStatus[reason.status] ?? "error";
}

export function rateNumber(value: number | string, lang: Lang) {
  return new Intl.NumberFormat(lang, {maximumFractionDigits:8}).format(Number(value));
}

export function calendarDate(iso: string, lang: Lang) {
  // A quote belongs to its calendar day in every dealer's time zone.
  return new Intl.DateTimeFormat(lang, {timeZone:"UTC"}).format(new Date(iso + "T00:00:00Z"));
}

export function LanguageSelect({lang, change}:{lang:Lang; change:(lang:Lang)=>void}) {
  return <label>{translations[lang].language}<select value={lang} onChange={e=>change(e.target.value as Lang)}>
    <option lang="hy" value="hy">Հայերեն</option><option lang="en" value="en">English</option><option lang="ru" value="ru">Русский</option>
  </select></label>;
}
