"""Export the activity display catalog from the sibling glconf TSV sources."""
import csv
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2]
tables = ['ActvOnlineCfg', 'ActvShopCfg', 'ActvShopGoodsCfg', 'ActvRewardCfg',
          'ActvTaskLotteryCfg', 'ActvTaskCfg', 'ActvLotteryPoolCfg', 'ActvLotteryRewardCfg', 'ActvItemCfg', 'BattleEquipCfg']
catalog = {}
for table in tables:
    with (root / 'glconf' / (table + '.tsv')).open(encoding='utf-8-sig', newline='') as source:
        rows = list(csv.reader(source, delimiter='\t'))
    names = rows[3]
    catalog[table] = [dict(zip(names, row)) for row in rows[9:] if row and row[0].strip()]
output = root / 'g1Client' / 'Assets' / 'Resources' / 'ActivityCatalog.json'
output.write_text(json.dumps(catalog, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
