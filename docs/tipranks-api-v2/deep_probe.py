"""Deep probe of all TipRanks payload.json files to build a comprehensive field catalog."""
import json, os

BASE = r'D:\repos\BullMonitor\repo1\docs\tipranks-api-v2'
TICKERS = ['BMY', 'GME']

def j(v, indent=2, max_len=600):
    s = json.dumps(v, indent=indent)
    return s[:max_len] + ('...' if len(s) > max_len else '')

def safe_load(ticker, tab):
    path = os.path.join(BASE, ticker, f'tipranks_{tab}.json')
    if not os.path.exists(path):
        return None
    return json.load(open(path, encoding='utf-8'))

def nav(obj, *keys):
    for k in keys:
        if obj is None: return None
        if isinstance(obj, list):
            try: obj = obj[int(k)]
            except: return None
        elif isinstance(obj, dict):
            obj = obj.get(k)
        else:
            return None
    return obj

print('=' * 80)
print('TIPRANKS PAYLOAD.JSON — DEEP FIELD PROBE')
print('=' * 80)

# ── stock-statistics ──────────────────────────────────────────────────────────
print('\n\n### stock-statistics')
d = safe_load('BMY', 'stock-statistics')
m = d['models']
s = m['stocks'][0]
print('\n[fundamentals]')
print(j(s['fundamentals'], max_len=1500))
print('\n[technical] (top keys + momentum + sma)')
tech = s['technical']
print('  top-level keys:', list(tech.keys()))
print('  momentum:', tech.get('momentum'))
print('  sma:', tech.get('sma'))
print('  ema:', tech.get('ema'))
print('  signals:', tech.get('signals'))
print('\n[financial.ttm.ratios]')
print(j(nav(s, 'financial', 'ttm', 'ratios'), max_len=1200))
print('\n[report]')
rpt = s.get('report', {})
print('  report keys:', list(rpt.keys()) if rpt else 'null')
print('  report.scoreBreakdown:', rpt.get('scoreBreakdown'))
print('  report.score:', rpt.get('score'))
print('  report.rating:', rpt.get('rating'))

# ── stock-forecast ────────────────────────────────────────────────────────────
print('\n\n### stock-forecast')
d = safe_load('BMY', 'stock-forecast')
m = d['models']
print('[ratings[0]] sample fields:')
r0 = m['ratings'][0] if m.get('ratings') else {}
print('  keys:', list(r0.keys()))
print('  priceTarget:', r0.get('priceTarget'))
print('  oldPriceTarget:', r0.get('oldPriceTarget'))
print('  action:', r0.get('action'))
print('\n[stocks_extra[0].analysts.consensus.month.all] — length:',
      len(nav(m, 'stocks_extra', 0, 'analysts', 'consensus', 'month', 'all') or []))
all_series = nav(m, 'stocks_extra', 0, 'analysts', 'consensus', 'month', 'all') or []
if all_series:
    print('  first:', all_series[0])
    print('  last: ', all_series[-1])
print('\n[stocks_extra[0].analysts.consensus.month.best] — length:',
      len(nav(m, 'stocks_extra', 0, 'analysts', 'consensus', 'month', 'best') or []))

# ── stock-aianalyst ───────────────────────────────────────────────────────────
print('\n\n### stock-aianalyst')
d = safe_load('BMY', 'stock-aianalyst')
m = d['models']
s = m['stocks'][0]
print('[fundamentals extended]')
fund = s['fundamentals']
print(j({k: v for k, v in fund.items() if k in [
    'beta','epsGrowth','epsTtm','payoutRatio','priceFreeCashFlowRatio',
    'enterpriseValue','yieldForward','returnOnEquity','revenueGrowth',
    'pegRatio','pe','priceToBook','priceToSales']}, max_len=800))
print('\n[report]')
rpt = s.get('report', {})
print('  keys:', list(rpt.keys()) if rpt else 'null')
print('  scoreBreakdown:', rpt.get('scoreBreakdown'))
print('\n[financial (aianalyst)]')
fin = s.get('financial', {})
print('  fin keys:', list(fin.keys())[:10] if fin else 'null')

# ── stock-technical-analysis ──────────────────────────────────────────────────
print('\n\n### stock-technical-analysis')
d = safe_load('BMY', 'stock-technical-analysis')
m = d['models']
se = m.get('stocks_extra', [])
if se:
    tech = se[0].get('technical', {})
    day = tech.get('day', {})
    print('[day.indicators — all keys + values]')
    print(j(day.get('indicators', {}), max_len=2000))
    print('\n[day.movingAverages]')
    print(j(day.get('movingAverages', {}), max_len=800))
    print('\n[day.scores]')
    print(j(day.get('scores', {}), max_len=400))

# ── stock-insider-trading ─────────────────────────────────────────────────────
print('\n\n### stock-insider-trading')
d = safe_load('BMY', 'stock-insider-trading')
m = d['models']
ratings = m.get('ratings', [])
print(f'Total insider ratings: {len(ratings)}')
print('\n[First 3 with holding]')
shown = 0
for r in ratings:
    if r.get('holding') and shown < 3:
        print(j({
            'action': r.get('action'),
            'holding': r.get('holding'),
            'stockAmount': r.get('stockAmount'),
            'date': r.get('date'),
        }, max_len=300))
        shown += 1
se = m.get('stocks_extra', [])
if se:
    insiders = se[0].get('insiders', {})
    print('\n[stocks_extra[0].insiders keys]:', list(insiders.keys()) if insiders else 'none')
    if insiders:
        for k, v in list(insiders.items())[:3]:
            print(f'  {k}:', j(v, max_len=300) if isinstance(v, (dict, list)) else v)

# ── stock-hedge-funds ─────────────────────────────────────────────────────────
print('\n\n### stock-hedge-funds')
d = safe_load('BMY', 'stock-hedge-funds')
m = d['models']
s = m['stocks'][0]
hf = s.get('hedgeFundActivity', {})
print('[hedgeFundActivity]')
print(j(hf, max_len=600))
se = m.get('stocks_extra', [])
if se:
    hfs = se[0].get('hedgeFunds', {})
    print('\n[stocks_extra[0].hedgeFunds top-level keys]:', list(hfs.keys()) if hfs else 'none')
    if isinstance(hfs, dict):
        for k, v in list(hfs.items())[:5]:
            if isinstance(v, list):
                print(f'  {k}[{len(v)}] sample:', j(v[0], max_len=200) if v else '[]')
            else:
                print(f'  {k}:', j(v, max_len=200))

# ── stock-investors ───────────────────────────────────────────────────────────
print('\n\n### stock-investors')
d = safe_load('BMY', 'stock-investors')
m = d['models']
stocks = m.get('stocks', [])
# find BMY
s = next((x for x in stocks if x.get('_id') == 'BMY'), stocks[0] if stocks else {})
inv = s.get('investorActivity', {})
print('[investorActivity]')
print(j(inv, max_len=600))

# ── stock-financials ──────────────────────────────────────────────────────────
print('\n\n### stock-financials')
d = safe_load('BMY', 'stock-financials')
m = d['models']
s = m['stocks'][0]
fin = s.get('financial', {})
print('[financial top keys]:', list(fin.keys())[:10])
ttm = fin.get('ttm', {})
print('[ttm keys]:', list(ttm.keys()))
ratios = ttm.get('ratios', {})
print('[ttm.ratios]')
print(j(ratios, max_len=1200))
se = m.get('stocks_extra', [])
if se:
    analysts = se[0].get('analysts', {})
    print('\n[stocks_extra[0].analysts keys]:', list(analysts.keys()) if analysts else 'none')

# ── stock-ownership ───────────────────────────────────────────────────────────
print('\n\n### stock-ownership')
d = safe_load('BMY', 'stock-ownership')
m = d['models']
s = m['stocks'][0]
own = s.get('ownership', {})
print('[ownership keys]:', list(own.keys()) if own else 'none')
ia = s.get('insiderActivity', {})
print('[insiderActivity]')
print(j(ia, max_len=400))
se = m.get('stocks_extra', [])
if se:
    stockOwn = se[0].get('stockOwnership', {})
    print('\n[stocks_extra[0].stockOwnership keys]:', list(stockOwn.keys()) if stockOwn else 'none')
    if stockOwn:
        for k, v in list(stockOwn.items())[:4]:
            print(f'  {k}:', j(v, max_len=200) if isinstance(v, (dict, list)) else v)

# ── stock-options-activity ────────────────────────────────────────────────────
print('\n\n### stock-options-activity')
d = safe_load('BMY', 'stock-options-activity')
m = d['models']
se = m.get('stocks_extra', [])
if se:
    opts = se[0].get('options', {})
    print('[options keys]:', list(opts.keys()) if opts else 'none')
    if opts:
        for k, v in list(opts.items())[:6]:
            if isinstance(v, list):
                print(f'  {k}[{len(v)}]:', j(v[0], max_len=200) if v else '[]')
            else:
                print(f'  {k}:', j(v, max_len=200))

# ── stock-earnings-calendar ───────────────────────────────────────────────────
print('\n\n### stock-earnings-calendar')
d = safe_load('BMY', 'stock-earnings-calendar')
m = d['models']
s = m['stocks'][0]
print('[earning]')
print(j(s.get('earning', {}), max_len=600))
print('\n[nextEarning]')
print(j(s.get('nextEarning', {}), max_len=400))

# ── GME-specific: check for unique signals ────────────────────────────────────
print('\n\n### GME — unique / contrasting signals')
for tab in ['stock-statistics', 'stock-hedge-funds', 'stock-options-activity']:
    d = safe_load('GME', tab)
    if not d: continue
    m = d['models']
    s = (m.get('stocks') or [{}])[0]
    se = (m.get('stocks_extra') or [{}])[0]
    if tab == 'stock-statistics':
        print(f'\nGME/{tab} — technical.momentum:', nav(s, 'technical', 'momentum'))
        print(f'GME/{tab} — shortSelling:', s.get('shortSelling'))
        print(f'GME/{tab} — fundamentals.returnOnEquity:', nav(s, 'fundamentals', 'returnOnEquity'))
    elif tab == 'stock-hedge-funds':
        print(f'\nGME/{tab} — hedgeFundActivity:', j(s.get('hedgeFundActivity', {}), max_len=300))
    elif tab == 'stock-options-activity':
        opts = se.get('options', {})
        print(f'\nGME/{tab} — options keys:', list(opts.keys()) if opts else 'none')
        if opts:
            for k, v in list(opts.items())[:4]:
                print(f'  {k}:', j(v, max_len=200) if isinstance(v, (dict, list)) else v)

print('\n\nDONE.')
