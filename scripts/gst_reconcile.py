"""Prototype CSV reconciliation; not a GST return validator."""
import csv, sys
from decimal import Decimal
def load(path):
    with open(path, newline='', encoding='utf-8-sig') as f:
        rows = {}
        for row in csv.DictReader(f):
            key = (row['gstin'].strip().upper(), row['invoice'].strip().upper())
            if key in rows: raise ValueError(f'Duplicate invoice: {key}')
            rows[key] = Decimal(row['tax'])
        return rows
def reconcile(a,b):
    return [(k, 'missing in portal' if k not in b else 'missing in books' if k not in a else 'matched' if a[k]==b[k] else 'tax mismatch') for k in sorted(a.keys()|b.keys())]
if __name__=='__main__':
    for key,status in reconcile(load(sys.argv[1]),load(sys.argv[2])): print(*key,status,sep=',')
