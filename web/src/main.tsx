import {useEffect,useRef,useState} from "react";
import {createRoot} from "react-dom/client";
import {ApiError,command,request,vehiclePath,type Card,type ExchangeRate,type Session,type VehicleRow} from "./api";
import {translations,type Lang,type Labels} from "./copy";
import VehicleCard,{statusText,type Action} from "./VehicleCard";
import {EntryDialog,Form,RateForm,type Values} from "./Forms";
import {trackLocalPreviewPage} from "./local-preview";
import {LanguageSelect, calendarDate, rateNumber, problemLabel} from "./locale";
import VehicleImport from "./VehicleImport";
import {importCopy} from "./import-copy";
import "./style.css";

type View={page:"inventory"|"rates"|"card"|"import";stockId?:string};
function locationView():View{
  const query=new URLSearchParams(location.search);
  if(query.get("stock"))return {page:"card",stockId:query.get("stock")!};
  const page=query.get("view");
  return {page:page==="rates" || page==="import"?page:"inventory"};
}

function App(){
  const [lang,setLang]=useState<Lang>(()=>{const l=localStorage.getItem("autoledger.language");return l==="en" || l==="ru" ? l : "hy"});
  const t=translations[lang];
  const [view,setView]=useState<View>(locationView);
  const [session,setSession]=useState<Session|null>(null), [rows,setRows]=useState<VehicleRow[]>([]), [total,setTotal]=useState(0);
  const [card,setCard]=useState<Card|null>(null),[loading,setLoading]=useState(true),[fault,setFault]=useState<keyof Labels | "">(""),[notice,setNotice]=useState<keyof Labels | "">("");
  const [action,setAction]=useState<Action|null>(null),[revision,reload]=useState(0);
  const [sessionLoad,recheck]=useState(0);
  const [rates,setRates]=useState<ExchangeRate[]>([]);
  const entryKey=useRef("");
  const sessionChannel=useRef<BroadcastChannel|null>(null);
  const role=session?.role?.toLowerCase() || "";
  const canManage=role==="owner";
  const roleLabel=({owner:t.owner,sales:t.salesRole,accountant:t.accountant} as Record<string,string>)[role];
  useEffect(()=>{document.documentElement.lang=lang;localStorage.setItem("autoledger.language",lang)},[lang]);
  function clear(){setCard(null);setRows([]);setRates([]);setTotal(0);setAction(null);setNotice("");setFault("")}
  function navigate(next:View){
    const url=new URL(location.href);url.search="";if(next.page==="card")url.searchParams.set("stock",next.stockId!);if(next.page==="rates" || next.page==="import")url.searchParams.set("view",next.page);
    history.pushState(null,"",url);clear();setView(next);
  }
  useEffect(()=>{function pop(){clear();setView(locationView())}window.addEventListener("popstate",pop);return()=>window.removeEventListener("popstate",pop)},[]);
  useEffect(()=>{
    const c=new AbortController();setLoading(true);setFault("");
    request<Session>("/session",undefined,undefined,c.signal).then(s=>{if(!c.signal.aborted){setSession(s);setLoading(false)}}).catch(e=>{if(!c.signal.aborted){setFault(problemLabel(e));setLoading(false)}});
    return()=>c.abort();
  },[sessionLoad]);
  function expire(){clear();setSession(null);recheck(n=>n+1)}
  useEffect(()=>{
    if(typeof BroadcastChannel!=="function")return;
    const channel=new BroadcastChannel("autoledger-session");
    sessionChannel.current=channel;
    channel.onmessage=expire;
    return()=>{sessionChannel.current=null;channel.close()};
  },[]);
  useEffect(()=>{
    function restore(event:PageTransitionEvent){if(event.persisted)expire()}
    window.addEventListener("pageshow",restore);
    return()=>window.removeEventListener("pageshow",restore);
  },[]);
  useEffect(()=>{
    if(!session?.authenticated || view.page==="import")return;
    const c=new AbortController();
    async function read(){
      setLoading(true);setFault("");
      try{
        if(view.page==="card"){
          const data=await request<Card>(vehiclePath(view.stockId!),undefined,undefined,c.signal);if(!c.signal.aborted)setCard(data);
        }else if(view.page==="inventory"){
          const data=await request<{items:VehicleRow[];total:number}>("/vehicles",undefined,undefined,c.signal);
          if(!c.signal.aborted){setRows(data.items);setTotal(data.total)}
        }else if(view.page==="rates"){
          const quotes=await request<ExchangeRate[]>("/exchange-rates",undefined,undefined,c.signal);
          if(!c.signal.aborted)setRates(quotes);
        }
      }catch(e){if(!c.signal.aborted){if(e instanceof ApiError && e.status===401)expire();else {clear();setFault(problemLabel(e))}}}
      finally{if(!c.signal.aborted)setLoading(false)}
    }
    void read();return()=>c.abort();
  },[view,session,revision]);
  async function post(path:string,body:object){
    try{await command(path,session?.csrfToken,body)}catch(e){if(e instanceof ApiError && e.status===401 && session?.authenticated)expire();throw e}
  }
  function openAction(a:Action){entryKey.current=crypto.randomUUID();setNotice("");setAction(a)}
  async function save(values:Values){
    const id=action==="new"?values.stockId:card!.stockId;
    const base=vehiclePath(id);
    switch(action){
      case "new":await post("/vehicles",{stockId:id,purchaseAmount:values.amount,purchaseCurrency:"USD"});break;
      case "cost":await post(base+"/costs",{category:values.category,amount:values.amount,currency:values.currency,rateDate:values.rateDate,requestId:entryKey.current});break;
      case "reserve":await post(base+"/reservations",{});break;
      case "release":await post(base+"/reservations/release",{});break;
      case "sale":await post(base+"/sales",{amountUsd:values.amount});break;
      case "payment":await post(base+"/payments",{amountUsd:values.amount,requestId:entryKey.current});break;
      default:return;
    }
    setAction(null);if(action==="new")navigate({page:"card",stockId:id});else reload(n=>n+1);setNotice("updated");
  }
  return <div className="app"><aside><a className="brand" href="./" onClick={e=>{e.preventDefault();navigate({page:"inventory"})}}><i aria-hidden="true"/><span>Auto<b>Ledger</b></span></a>
    {session?.authenticated && <nav><button aria-current={view.page==="inventory" || view.page==="card"?"page":undefined} onClick={()=>navigate({page:"inventory"})}>{t.inventory}</button>
    {canManage && <><button aria-current={view.page==="rates"?"page":undefined} onClick={()=>navigate({page:"rates"})}>{t.rates}</button>
      <button aria-current={view.page==="import"?"page":undefined} onClick={()=>navigate({page:"import"})}>{importCopy[lang].title}</button></>}</nav>}
    <div className="side-bottom"><LanguageSelect lang={lang} change={setLang}/></div></aside>
    <div className="main"><div className="top"><span>{t.desk}</span>{session?.authenticated && <div><b>{session.userName}</b><span>{roleLabel}</span><button onClick={async()=>{try{await post("/logout",{});sessionChannel.current?.postMessage("changed");expire()}catch(e){setFault(problemLabel(e))}}}>{t.logout}</button></div>}</div>
    <main>{fault && <p className="error" role="alert">{t[fault]} <button onClick={()=>session?.authenticated?reload(n=>n+1):recheck(n=>n+1)}>{t.retry}</button></p>}
      {notice && <p className="notice" role="status">{t[notice]}</p>}
      {!session?.authenticated ? (session && <section className="login"><div className="overline">AutoLedger</div><h1>{t.identity}</h1>
        <Form t={t} submitLabel={t.signIn} onSubmit={async v=>{const next=await request<Session>("/login",session.csrfToken,{userName:v.userName,password:v.password});sessionChannel.current?.postMessage("changed");clear();setSession(next)}}>
          <label>{t.identity}<input name="userName" autoComplete="username" required /></label>
          <label>{t.password}<input name="password" type="password" autoComplete="current-password" required /></label></Form></section>) :
      view.page==="import" ? (canManage ?
        <VehicleImport key={session.userName} lang={lang} csrfToken={session.csrfToken} onExpired={expire}/> :
        <section><p role="alert">{t.denied}</p><button onClick={()=>navigate({page:"inventory"})}>{t.back}</button></section>) :
      view.page==="card" && card ? <VehicleCard card={card} t={t} lang={lang} role={role} onAction={openAction} back={()=>navigate({page:"inventory"})}/> :
      view.page==="rates" && canManage ? <><h1>{t.rates}</h1><div className="rate-layout"><RateForm t={t} onSubmit={async v=>{await post("/exchange-rates",{currency:v.currency,rateDate:v.rateDate,unitsPerUsd:v.unitsPerUsd,source:v.source});setNotice("rateSaved");reload(n=>n+1)}}/>
      {rates.length>0 && <section className="panel"><div className="scroll"><table><thead><tr><th>{t.currency}</th><th>{t.date}</th><th>{t.rate}</th><th>{t.source}</th></tr></thead><tbody>{rates.map(r=><tr key={r.currency+r.rateDate}><th>{r.currency}</th><td><time dateTime={r.rateDate}>{calendarDate(r.rateDate,lang)}</time></td><td>{rateNumber(r.unitsPerUsd,lang)}</td><td>{r.source}</td></tr>)}</tbody></table></div></section>}</div></> :
      view.page==="inventory" ? <><header className="heading"><div><div className="overline">{t.records} / {total.toLocaleString(lang)}</div><h1>{t.inventory}</h1></div>{canManage && <button className="solid" onClick={()=>openAction("new")}>{t.create}</button>}</header>
        <section className="panel"><header><h2>{t.lookup}</h2></header><Form className="lookup" t={t} submitLabel={t.open} onSubmit={async v=>navigate({page:"card",stockId:v.stockId})}><label>{t.stock}<input name="stockId" required maxLength={64} placeholder="AL-DEMO-001"/></label></Form></section>
        <section className="panel"><div className="scroll"><table><thead><tr><th>{t.stock}</th><th>{t.status}</th></tr></thead><tbody>
          {rows.map(row=><tr key={row.stockId}><th><button className="link" onClick={()=>navigate({page:"card",stockId:row.stockId})}>{row.stockId}</button></th>
          <td>{statusText(row.status,t)}</td></tr>)}</tbody></table></div>
          {!loading&&!fault&&rows.length===0&&<p>{t.empty}</p>}</section></> : view.page==="card"&&!loading&&!card ? <button onClick={()=>navigate({page:"inventory"})}>{t.back}</button>:null}
      {loading&&view.page!=="import"&&<p role="status">{t.loading}</p>}
      {session?.authenticated && action && <EntryDialog key={action} action={action} t={t} lang={lang} changeLang={setLang} close={()=>setAction(null)} submit={save}/>}
    </main></div></div>;
}
const stopPreviewTracking = trackLocalPreviewPage();
if (stopPreviewTracking) import.meta.hot?.dispose(stopPreviewTracking);
createRoot(document.getElementById("root")!).render(<App/>);
