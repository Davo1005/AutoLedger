import {useEffect, useRef, useState} from "react";
import {calendarDate, problemLabel, rateNumber} from "./locale";
import {downloadCsv, vehiclePath, type Card, type Amount} from "./api";
import type {Labels, Lang} from "./copy";

export type Action = "new" | "cost" | "sale" | "payment" | "reserve" | "release";
export function money(value: Amount | undefined, lang: Lang, currency="USD") {
  if (value == null) return "—";
  return new Intl.NumberFormat(lang, {minimumFractionDigits:2,maximumFractionDigits:2}).format(Number(value)) + " " + currency;
}
export function statusText(status:string, t:Labels) {
  return ({instock:t.available,acquired:t.available,reserved:t.reserved,sold:t.sold} as Record<string,string>)[status.toLowerCase()] || status;
}
function ExportLink({stockId, lang, t}:{stockId:string;lang:Lang;t:Labels}) {
  const pending = useRef<AbortController | null>(null);
  const [error, setError] = useState<keyof Labels | "">("");
  useEffect(()=>()=>pending.current?.abort(),[stockId,lang]);
  const path = vehiclePath(stockId) + "/export.csv?language=" + lang;
  return <>
    <a className="download" href={"/api/v1"+path} download onClick={async event=>{
      if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      if (pending.current && !pending.current.signal.aborted) return;
      const controller = new AbortController();
      pending.current = controller;
      setError("");
      try {
        const csv = await downloadCsv(path,controller.signal);
        if (controller.signal.aborted) return;
        const file = document.createElement("a");
        file.href = URL.createObjectURL(csv);
        file.download = stockId+"."+lang+".csv";
        try { file.click(); } finally { setTimeout(()=>URL.revokeObjectURL(file.href),0); }
      } catch (reason) {
        if (!controller.signal.aborted) setError(problemLabel(reason));
      } finally {
        if (pending.current===controller) pending.current = null;
      }
    }}>{t.download} ↓</a>
    {error && <p role="alert" className="error">{t[error]}</p>}
  </>;
}

type Props={card:Card; t:Labels; lang:Lang; role:string; onAction:(action:Action)=>void; back:()=>void};

export default function VehicleCard({card,t,lang,role,onAction,back}:Props) {
  const canWrite = ["owner","sales"].includes(role);
  const costAccess = card.landedCostUsd != null;
  const sold = !!card.sale || card.status.toLowerCase()==="sold";
  const reserved = card.status.toLowerCase()==="reserved";
  return <>
    <button className="crumb" onClick={back}>← {t.inventory}</button>
    <header className="heading"><div><div className="overline">{t.record}</div><h1>{card.stockId}</h1></div>
      <div className="state-block"><span className={"status "+(sold?"sold":"")}>{statusText(card.status,t)}</span>
        {reserved && card.reservationExpiresUtc && <small>{t.expires} · <time dateTime={card.reservationExpiresUtc}>{new Date(card.reservationExpiresUtc).toLocaleString(lang)}</time></small>}</div></header>
    {costAccess && <div className="metrics">
      <div><span>{t.purchase}</span><strong>{money(card.purchaseUsd,lang)}</strong></div>
      <div className="primary"><span>{t.landed}</span><strong data-testid="landed">{money(card.landedCostUsd,lang)}</strong></div>
      <div><span>{t.gross}</span><strong data-testid="profit">{money(card.sale?.grossProfitUsd,lang)}</strong></div></div>}
    {costAccess && <section className="panel"><header><h2>{t.costs}</h2>{canWrite && role!=="sales" && !sold && <button onClick={()=>onAction("cost")}>{t.add}</button>}</header>
      <div className="scroll"><table><thead><tr>{[t.expense,t.original,t.rate,t.date,t.source,t.usd].map(h=><th key={h}>{h}</th>)}</tr></thead>
      <tbody><tr><th scope="row">{t.acquisition}</th><td>{money(card.purchaseAmount,lang,card.purchaseCurrency)}</td><td>1</td><td>—</td><td>—</td><td>{money(card.purchaseUsd,lang)}</td></tr>
      {card.costs?.map(c=><tr key={c.id}><th scope="row">{c.category.toLowerCase()==="repair"?t.repair:c.category.toLowerCase()==="shipping"?t.shipping:c.category.toLowerCase()==="other"?t.other:c.category}</th>
        <td>{money(c.amount,lang,c.currency)}</td><td>{rateNumber(c.unitsPerUsd,lang)}</td><td><time dateTime={c.rateDate}>{calendarDate(c.rateDate,lang)}</time></td><td>{c.rateSource}</td><td>{money(c.amountUsd,lang)}</td></tr>)}</tbody></table></div></section>}
    <section className="panel"><header><h2>{t.settlement}</h2><div className="actions">
      {canWrite && !sold && !reserved && <button onClick={()=>onAction("reserve")}>{t.reserve}</button>}
      {canWrite && !sold && reserved && <button onClick={()=>onAction("release")}>{t.release}</button>}
      {canWrite && !sold && <button className="solid" onClick={()=>onAction("sale")}>{t.sale}</button>}
      {role==="owner" && sold && Number(card.balanceDueUsd)>0 && <button className="solid" onClick={()=>onAction("payment")}>{t.pay}</button>}
    </div></header>
    <dl className="settlement">{[[t.sales,(card.saleCount ?? 0).toLocaleString(lang)],[t.proceeds,money(card.sale?.amountUsd,lang)],[t.paid,money(card.paidUsd,lang)],[t.balance,money(card.balanceDueUsd,lang)]].map(([k,v])=><div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}</dl></section>
    {costAccess && <ExportLink stockId={card.stockId} t={t} lang={lang}/>}
  </>;
}
