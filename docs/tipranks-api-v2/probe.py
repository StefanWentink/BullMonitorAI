import json, os
base = r'D:\repos\BullMonitor\repo1\docs\tipranks-api-v2'
for ticker in ['BMY','GME']:
    for tab in ['stock-financials','stock-ownership','stock-options-activity','stock-dividends','stock-exposure','stock-risk-factors','stock-revenue','stock-hedge-funds','stock-insider-trading']:
        path = os.path.join(base, ticker, f'tipranks_{tab}.json')
        if not os.path.exists(path): continue
        d = json.load(open(path, encoding='utf-8'))
        m = d.get('models', {})
        stocks = m.get('stocks', [])
        se = m.get('stocks_extra', [])
        s = stocks[0] if stocks else {}
        print(f'{ticker}/{tab}: stocks[0]={list(s.keys())[:10]}')
        if se:
            print(f'  stocks_extra[0]={list(se[0].keys())[:10]}')
