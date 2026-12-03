"""Export the activity display catalog from the sibling glconf TSV sources."""
import argparse
import csv
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2]
tables = ['ActvOnlineCfg', 'ActvShopCfg', 'ActvShopGoodsCfg', 'ActvRewardCfg',
          'ActvTaskLotteryCfg', 'ActvTaskCfg', 'ActvLotteryPoolCfg', 'ActvLotteryRewardCfg', 'ActvItemCfg', 'BattleEquipCfg']
output = Path(__file__).resolve().parents[1] / 'Assets' / 'Resources' / 'ActivityCatalog.json'
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--table', choices=tables, help='Update a single table in the existing catalog.')
args = parser.parse_args()
catalog = json.loads(output.read_text(encoding='utf-8')) if args.table else {}
for table in ([args.table] if args.table else tables):
    with (root / 'glconf' / (table + '.tsv')).open(encoding='utf-8-sig', newline='') as source:
        rows = list(csv.reader(source, delimiter='\t'))
    names = rows[3]
    catalog[table] = [dict(zip(names, row)) for row in rows[9:] if row and row[0].strip()]
output.write_text(json.dumps(catalog, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
