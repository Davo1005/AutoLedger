import assert from "node:assert/strict";
import {mkdir, readFile, writeFile} from "node:fs/promises";
import path from "node:path";
import {chromium} from "playwright";

const origin=new URL(process.env.AUTOLEDGER_WEB_ORIGIN || "http://127.0.0.1:5412");
if(!["localhost","127.0.0.1","[::1]"].includes(origin.hostname))throw Error("Use a disposable local AutoLedger database.");
const password=process.env.AUTOLEDGER_DEMO_PASSWORD || process.env.AutoLedger__DemoPassword;
if(!password)throw Error("Supply AUTOLEDGER_DEMO_PASSWORD for your own local fixture.");
const stock=process.env.AUTOLEDGER_TEST_STOCK || "AL-DEMO-001";
const evidence=path.resolve(process.env.AUTOLEDGER_EVIDENCE_DIR || "../.local/frontend-001",new Date().toISOString().replace(/[:.]/g,"-"));
await mkdir(evidence,{recursive:true});

const launched=await chromium.launch({channel:process.env.AUTOLEDGER_BROWSER_CHANNEL || "msedge",headless:true});
try{
  const context=await launched.newContext({viewport:{width:1366,height:850},acceptDownloads:true});
  context.setDefaultTimeout(15000);
  const page=await context.newPage(), steps=[], network=[];
  context.on("response",r=>{
    const url=new URL(r.url());
    if(url.pathname.startsWith("/api/v1/"))network.push({method:r.request().method(),path:url.pathname,status:r.status()});
  });
  const button=(p,name)=>p.getByRole("button",{name,exact:true});
  const field=(p,name)=>p.getByLabel(name,{exact:true});
  const heading=(p,name)=>p.getByRole("heading",{name,exact:true}).waitFor();
  async function namedDialog(p,name){
    await button(p,name).click();
    const d=p.getByRole("dialog",{name,exact:true});await d.waitFor();return d;
  }
  async function submit(d,name="Save"){
    await button(d,name).click();
    await d.waitFor({state:"hidden"});
  }
  async function visitStock(p){
    await button(p,"Vehicle records").first().click();
    await field(p,"Stock ID").fill(stock);await button(p,"Open vehicle").click();await heading(p,stock);
  }
  async function expectAmount(p,testid,value){
    await p.getByTestId(testid).filter({hasText:value}).waitFor();
  }
  async function saveRate(date,rate){
    const listed=page.waitForResponse(r=>new URL(r.url()).pathname.endsWith("/exchange-rates") && r.request().method()==="GET");
    await button(page,"Exchange rates").click();
    assert.equal((await listed).status(),200);
    await heading(page,"Exchange rates");
    // A rerun in the same fixture may reuse the original identical daily quote.
    await page.getByText("Loading…",{exact:true}).waitFor({state:"hidden"});
    const row=page.getByRole("row").filter({has:page.locator(`time[datetime="${date}"]`)});
    if(await row.count()){
      assert.match(await row.innerText(),new RegExp(rate));assert.match(await row.innerText(),/DEMO-FX/);
    }else{
      await field(page,"Rate date").fill(date);await field(page,"Units per USD").fill(rate);
      await field(page,"Rate source").fill("DEMO-FX");await button(page,"Save").click();
      await row.filter({hasText:"DEMO-FX"}).waitFor();
    }
  }
  async function expense(category,amount,currency){
    const dialog=await namedDialog(page,"Add expense");
    await field(dialog,"Expense type").selectOption(category);await field(dialog,"Currency").selectOption(currency);
    await field(dialog,"Amount").fill(amount);await field(dialog,"Rate date").fill("2026-12-01");await submit(dialog);
  }
  await page.goto(origin.href);
  await page.locator(".side-bottom select").selectOption("en");
  await field(page,"Login").fill("owner");await field(page,"Password").fill(password);await button(page,"Sign in").click();
  await heading(page,"Vehicle records");
  const d=await namedDialog(page,"Register vehicle");
  await field(d,"Stock ID").fill(stock);await field(d,"Purchase price (USD)").fill("12000");
  await submit(d);await heading(page,stock);await expectAmount(page,"landed","12,000.00 USD");steps.push("purchase");
  await expense("Shipping","2500","USD");await expectAmount(page,"landed","14,500.00 USD");
  await saveRate("2026-12-01","400");await visitStock(page);await expense("Repair","400000","AMD");
  await expectAmount(page,"landed","15,500.00 USD");steps.push("shipping and converted repair");
  await saveRate("2026-12-02","410");await visitStock(page);await page.reload();await heading(page,stock);
  const repair=page.getByRole("row").filter({has:page.getByRole("rowheader",{name:"Repair",exact:true})});
  const snapshot=await repair.locator("th,td").allTextContents();
  assert.deepEqual(snapshot,["Repair","400,000.00 AMD","400","12/1/2026","DEMO-FX","1,000.00 USD"]);
  assert.equal(await repair.locator("time").getAttribute("datetime"),"2026-12-01");
  await expectAmount(page,"landed","15,500.00 USD");steps.push("historic rate retained after 410 quote and reload");
  await page.screenshot({path:path.join(evidence,"cost-ledger.png"),fullPage:true});
  await submit(await namedDialog(page,"Reserve vehicle"),"Reserve vehicle");await page.locator(".status").filter({hasText:"Reserved"}).waitFor();
  await submit(await namedDialog(page,"Release reservation"),"Release reservation");
  await page.locator(".status").filter({hasText:"In stock"}).waitFor();
  await submit(await namedDialog(page,"Reserve vehicle"),"Reserve vehicle");
  await page.locator(".status").filter({hasText:"Reserved"}).waitFor();
  steps.push("reserved vehicle released, returned to stock and reserved again");
  const second=await context.newPage();await second.goto(page.url());await heading(second,stock);
  const stale=await namedDialog(second,"Record sale");await field(stale,"Sale price (USD)").fill("18000");
  const sale=await namedDialog(page,"Record sale");await field(sale,"Sale price (USD)").fill("18000");await submit(sale,"Confirm sale");
  await expectAmount(page,"profit","2,500.00 USD");
  const duplicateResponse=second.waitForResponse(r=>new URL(r.url()).pathname.endsWith("/sales")&&r.request().method()==="POST");
  await button(stale,"Confirm sale").click();assert.equal((await duplicateResponse).status(),409);
  await stale.getByRole("alert").waitFor();await second.reload();await heading(second,stock);
  assert.equal(await second.locator("dt").filter({hasText:"Recorded sales"}).locator("+ dd").textContent(),"1");
  await second.close();steps.push("reservation, sale and stale duplicate sale refused");
  const payment=await namedDialog(page,"Record payment");await field(payment,"Amount (USD)").fill("6000");await submit(payment);await page.reload();await heading(page,stock);
  const totals=Object.fromEntries(await page.locator("dl>div").evaluateAll(rows=>rows.map(r=>[r.querySelector("dt").textContent,r.querySelector("dd").textContent])));
  assert.deepEqual(totals,{"Recorded sales":"1","Sale price":"18,000.00 USD","Payments received":"6,000.00 USD","Balance due":"12,000.00 USD"});
  await expectAmount(page,"profit","2,500.00 USD");steps.push("partial payment and reopened receivable");
  const download=page.waitForEvent("download");await page.getByRole("link",{name:"Download CSV"}).click();
  const englishExport=await download;
  assert.equal(englishExport.suggestedFilename(),stock+".en.csv");
  const csv=await readFile(await englishExport.path(),"utf8");
  assert(csv.includes(stock));assert(csv.includes('"15,500.00"'));assert(csv.includes('"12,000.00"'));steps.push("export");
  await page.screenshot({path:path.join(evidence,"sale-and-payment.png"),fullPage:true});
  for(const [lang,label] of [["ru","Себестоимость"],["hy","Ինքնարժեք"]]){
    await page.locator(".side-bottom select").selectOption(lang);await page.getByText(label,{exact:true}).waitFor();
    const received=page.waitForEvent("download");
    await page.locator("a.download").click();
    const doc=await received;
    assert.equal(doc.suggestedFilename(),stock+"."+lang+".csv");
    const content=await readFile(await doc.path(),"utf8");
    assert(content.split("\r\n")[0].includes(label));
    assert(content.split("\r\n")[1].startsWith(stock+","));
  }
  await page.setViewportSize({width:390,height:844});assert(await page.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth));
  await page.screenshot({path:path.join(evidence,"mobile-hy.png"),fullPage:true});steps.push("localized card and mobile layout");
  await page.locator(".side-bottom select").selectOption("en");
  for(const role of ["sales","accountant"]){
    await button(page,"Sign out").click();
    const roleSetting=role==="sales"?"AutoLedger__SalesPassword":"AutoLedger__AccountantPassword";
    await field(page,"Login").fill(role);await field(page,"Password").fill(process.env[roleSetting] || password);await button(page,"Sign in").click();
    await visitStock(page);
    const exposesCosts=role==="accountant";
    assert.equal(await page.getByTestId("landed").count(),exposesCosts?1:0);
    assert.equal(await page.getByTestId("profit").count(),exposesCosts?1:0);
    assert.equal(await page.getByRole("link",{name:"Download CSV"}).count(),exposesCosts?1:0);
    assert.equal(await button(page,"Record payment").count(),0);
  }
  steps.push("sales cost privacy and read-only accountant card");
  const report={ticket:"autoledger-001",origin:origin.origin,stock,checkedUtc:new Date().toISOString(),steps,repair:snapshot,landedCostUsd:"15500.00",grossProfitUsd:"2500.00",...totals,csv:csv.trim(),network};
  await writeFile(path.join(evidence,"observations.json"),JSON.stringify(report,null,2));console.log("PASS",steps.length,"checks",evidence);
}finally{await launched.close()}
