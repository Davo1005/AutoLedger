import {useEffect, useRef, useState} from "react";
import {ApiError, request} from "./api";
import {translations, type Lang, type Labels} from "./copy";
import {importCopy} from "./import-copy";
import {problemLabel} from "./locale";

type ImportRow = {line:number; stockId:string; purchaseAmount:string; purchaseCurrency:string; errors:string[]};
type ImportResult = {rows:ImportRow[]; fileErrors:string[]; savedCount:number};
type Report = {csv:string; result:ImportResult};
type Operation = "preview" | "commit";
type ImportLabel = keyof typeof importCopy.en;
type Fault = {importKey:ImportLabel} | {commonKey:keyof Labels};
const maxBytes = 128 * 1024;
const template = "stockId,purchaseAmount,purchaseCurrency\r\nAL-IMPORT-001,12000.00,USD\r\n";

function cleanPreview(result:ImportResult) {
  return result.savedCount===0 && result.rows.length>0 && !result.fileErrors.length &&
    result.rows.every(row=>row.errors.length===0);
}

function isResult(value:unknown):value is ImportResult {
  if (!value || typeof value!=="object") return false;
  const r = value as Partial<ImportResult>;
  return Number.isSafeInteger(r.savedCount) && Array.isArray(r.fileErrors) && r.fileErrors.every(e=>typeof e==="string") &&
    Array.isArray(r.rows) && r.rows.every(row=>row && Number.isSafeInteger(row.line) && typeof row.stockId==="string" &&
      typeof row.purchaseAmount==="string" && typeof row.purchaseCurrency==="string" &&
      Array.isArray(row.errors) && row.errors.every((e:unknown)=>typeof e==="string"));
}

export default function VehicleImport({lang,csrfToken,onExpired}:{lang:Lang;csrfToken:string;onExpired:()=>void}) {
  const t = translations[lang];
  const text = importCopy[lang];
  const [file,setFile] = useState<File|null>(null);
  const [report,setReport] = useState<Report|null>(null);
  const [fault,setFault] = useState<Fault|null>(null);
  const [busy,setBusy] = useState<Operation|null>(null);
  const pending = useRef<AbortController|null>(null);
  const picker = useRef<HTMLInputElement>(null);
  useEffect(()=>()=>pending.current?.abort(),[]);

  function replaceFile(next:File|null) {
    pending.current?.abort();
    pending.current=null;
    setBusy(null);
    setReport(null);
    setFault(null);
    setFile(next);
  }
  function cancel() {
    replaceFile(null);
    if (picker.current) { picker.current.value=""; picker.current.focus(); }
  }
  async function submit(operation:Operation) {
    if (!file || pending.current || report?.result.savedCount) return;
    if (operation==="commit" && (!report || !cleanPreview(report.result))) return;
    const controller=new AbortController();
    pending.current=controller;
    setBusy(operation);
    setFault(null);
    let csv=report?.csv ?? "";
    try {
      if (operation==="preview") {
        setReport(null);
        if (file.size>maxBytes) { setFault({importKey:"file_too_large"}); return; }
        const bytes=await file.arrayBuffer();
        controller.signal.throwIfAborted();
        try { csv=new TextDecoder("utf-8",{fatal:true,ignoreBOM:true}).decode(bytes); }
        catch { setFault({importKey:"invalid_csv"}); return; }
      }
      const result=await request<unknown>("/vehicle-imports/"+operation,csrfToken,{csv},controller.signal);
      controller.signal.throwIfAborted();
      if (!isResult(result)) throw new Error("Unexpected vehicle import response");
      if (operation==="commit" && result.savedCount!==report!.result.rows.length) throw new Error("Unexpected saved count");
      setReport({csv,result});
    } catch (reason) {
      if (controller.signal.aborted) return;
      if (reason instanceof ApiError && reason.status===401) { onExpired(); return; }
      if (operation==="commit" && reason instanceof ApiError && reason.status===409 &&
          isResult(reason.payload) && reason.payload.savedCount===0 && !cleanPreview(reason.payload)) {
        setReport({csv,result:reason.payload});
      } else {
        setReport(null);
        if (reason instanceof ApiError && reason.status>0 && reason.status<500) setFault({commonKey:problemLabel(reason)});
        else if (operation==="commit") setFault({importKey:"uncertain"});
        else if (reason instanceof ApiError) setFault({commonKey:problemLabel(reason)});
        else setFault({importKey:"readError"});
      }
    } finally {
      if (pending.current===controller && !controller.signal.aborted) {
        pending.current=null;
        setBusy(null);
      }
    }
  }

  function reasonText(code:string) {
    if (code==="invalid_stock_id") return t.stockFormat;
    return Object.hasOwn(text,code) ? text[code as ImportLabel] : t.invalid;
  }
  const errorFields:Record<string,string> = {
    invalid_amount:t.purchase, unsupported_currency:t.currency, invalid_stock_id:t.stock,
    duplicate_in_file:t.stock, already_exists:t.stock, wrong_column_count:text.line
  };
  const result=report?.result;
  const ready=result && cleanPreview(result);
  const saved=result?.savedCount ?? 0;
  const fixRows=result?.rows.filter(row=>row.errors.length>0).length ?? 0;
  return <section className="vehicle-import" aria-labelledby="import-title">
    <header className="heading"><h1 id="import-title">{text.title}</h1>
      <a href={"data:text/csv;charset=utf-8,"+encodeURIComponent(template)} download="autoledger-vehicles.csv">{text.template}</a>
    </header>
    <p id="import-guide">{text.guide}</p>
    <div className="import-controls">
      <label className="import-picker">{file?text.replace:text.choose}
        <input id="import-file" ref={picker} type="file" accept=".csv,text/csv" aria-describedby="import-guide import-filename" disabled={busy==="commit"}
          onClick={event=>{event.currentTarget.value="";}}
          onChange={event=>{const next=event.currentTarget.files?.[0]; if (next) replaceFile(next);}}/>
      </label>
      <span id="import-filename">{file?.name}</span>
      <button type="button" disabled={!file || !!busy || saved>0} onClick={()=>void submit("preview")}>{text.preview}</button>
      <button type="button" className="solid" disabled={!ready || !!busy} onClick={()=>void submit("commit")}>{text.commit}</button>
      {file && !saved && <button type="button" disabled={busy==="commit"} onClick={cancel}>{t.cancel}</button>}
    </div>
    <p role="status">{busy==="preview"?text.reading:busy==="commit"?text.saving:result &&
      <>{saved===0 && (ready?text.ready:text.corrected)} {text.validRows} · {(result.rows.length-fixRows).toLocaleString(lang)}
        {" · "}{text.fixRows} · {fixRows.toLocaleString(lang)}{" · "}{text.saved} · {saved.toLocaleString(lang)}</>}</p>
    {fault && <p className="error" role="alert">{"commonKey" in fault?t[fault.commonKey]:text[fault.importKey]}</p>}
    {!!result?.fileErrors.length && <ul className="error" role="alert">{result.fileErrors.map(code=><li key={code}>{reasonText(code)}</li>)}</ul>}
    {!!result?.rows.length && <div className="scroll"><table>
      <caption>{text.rows}</caption>
      <thead><tr>{[text.line,t.stock,t.purchase,t.currency,text.result].map(heading=><th scope="col" key={heading}>{heading}</th>)}</tr></thead>
      <tbody>{result.rows.map(row=><tr key={row.line}>
        <th scope="row">{row.line.toLocaleString(lang)}</th><td>{row.stockId}</td><td>{row.purchaseAmount}</td><td>{row.purchaseCurrency}</td>
        <td>{row.errors.length ? <ul>{row.errors.map(code=><li key={code}>
          {Object.hasOwn(errorFields,code) && <strong>{errorFields[code]} · </strong>}{reasonText(code)}
        </li>)}</ul>:text.valid}</td>
      </tr>)}</tbody>
    </table></div>}
  </section>;
}
