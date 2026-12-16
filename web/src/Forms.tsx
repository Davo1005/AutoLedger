import {useEffect,useRef,useState, type FormEvent, type ReactNode} from "react";
import type {Labels, Lang} from "./copy";
import {LanguageSelect, problemLabel} from "./locale";
import type {Action} from "./VehicleCard";

export type Values = Record<string,string>;
export type Submit = (values:Values)=>Promise<void>;

export function Form({onSubmit,children,t,submitLabel,className}:{onSubmit:Submit;children:ReactNode;t:Labels;submitLabel:string;className?:string}){
  const [busy,setBusy]=useState(false), [error,setError]=useState<keyof Labels | "">(""); const lock=useRef(false);
  async function submit(e:FormEvent<HTMLFormElement>){
    e.preventDefault(); if(lock.current)return;
    if (!e.currentTarget.checkValidity()) {
      setError("invalid");
      e.currentTarget.querySelector<HTMLElement>("input:invalid, select:invalid")?.focus();
      return;
    }
    const values=Object.fromEntries(Array.from(new FormData(e.currentTarget),([k,v])=>[k,k==="password"?String(v):String(v).trim()]));
    lock.current=true;setBusy(true);setError("");
    try{await onSubmit(values)}catch(reason){setError(problemLabel(reason))}
    finally{lock.current=false;setBusy(false)}
  }
  return <form noValidate onSubmit={submit} className={className}><fieldset disabled={busy}>{children}
    {error && <p role="alert" className="error">{t[error]}</p>}
    <button className="solid submit" type="submit">{busy?t.busy:submitLabel}</button></fieldset></form>;
}
export function AmountInput({label,name="amount"}:{label:string;name?:string}){
  return <label>{label}<input name={name} type="number" inputMode="decimal" min="0.01" step="0.01" required /></label>
}
export function RateForm({t,onSubmit}:{t:Labels;onSubmit:Submit}){
  return <section className="panel form-panel"><p>{t.rateHint}</p><Form t={t} onSubmit={onSubmit} submitLabel={t.save}>
    <div className="pair"><label>{t.currency}<select name="currency"><option>AMD</option></select></label><label>{t.date}<input name="rateDate" type="date" required/></label></div>
    <label>{t.rate}<input name="unitsPerUsd" type="number" inputMode="decimal" min="0.0001" max="1000000" step="0.00000001" required/></label>
    <label>{t.source}<input name="source" maxLength={100} required/></label></Form></section>
}
type DialogProps={action:Action;t:Labels;lang:Lang;changeLang:(value:Lang)=>void;close:()=>void;submit:Submit};
export function EntryDialog({action,t,lang,changeLang,close,submit}:DialogProps){
  const ref=useRef<HTMLDialogElement>(null);
  const [currency,setCurrency]=useState("USD");
  useEffect(()=>{const el=ref.current;if(!el)return; el.showModal();return()=>el.close()},[]);
  const title={new:t.create,cost:t.add,sale:t.sale,payment:t.pay,reserve:t.reserve,release:t.release}[action];
  return <dialog ref={ref} onCancel={close} aria-labelledby="entry-title"><header><h2 id="entry-title">{title}</h2><button onClick={close} aria-label={t.close}>×</button></header>
    <LanguageSelect lang={lang} change={changeLang}/>
    <Form t={t} onSubmit={submit} submitLabel={action==="sale"?t.confirm:action==="release"?t.release:action==="reserve"?t.reserve:t.save}>
      {action==="new" && <><label>{t.stock}<input name="stockId" maxLength={40} pattern="[A-Za-z0-9][A-Za-z0-9\-]{0,39}" required /></label><AmountInput label={t.purchase+" (USD)"}/></>}
      {action==="cost" && <><label>{t.expense}<select name="category"><option value="Shipping">{t.shipping}</option><option value="Repair">{t.repair}</option></select></label>
      <div className="pair"><AmountInput label={t.amount}/><label>{t.currency}<select name="currency" value={currency} onChange={e=>setCurrency(e.target.value)}><option>USD</option><option>AMD</option></select></label></div>
      <label>{t.date}<input type="date" name="rateDate" required /></label>{currency==="AMD" && <p>{t.rateHelp}</p>}</>}
      {action==="sale" && <><p>{t.saleHint}</p><AmountInput label={t.proceeds+" (USD)"}/></>}
      {action==="payment" && <AmountInput label={t.amount+" (USD)"}/>}
      {action==="reserve" && <p>{t.reserve}?</p>}
      {action==="release" && <p>{t.release}?</p>}
    </Form></dialog>
}
