<?php
declare(strict_types=1);

function mapVoucherFields(array $v): array {
    $vNumber = trim((string)($v['voucherNumber'] ?? ($v['VoucherNumber'] ?? '')));
    $vGuidRaw = $v['guid'] ?? ($v['Guid'] ?? null);
    $vGuid = trim((string)($vGuidRaw !== null && $vGuidRaw !== '' ? $vGuidRaw : $vNumber));
    if ($vGuid === '') {
        return ['error' => 'VALIDATION_ERROR'];
    }
    return [
        'tally_guid' => $vGuid,
        'alter_id' => (int)($v['alterId'] ?? ($v['AlterId'] ?? 0)),
        'voucher_number' => $vNumber,
        'voucher_type' => $v['voucherType'] ?? ($v['VoucherType'] ?? 'Sales'),
        'voucher_date' => substr((string)($v['voucherDate'] ?? ($v['VoucherDate'] ?? ($v['date'] ?? ($v['Date'] ?? '')))), 0, 10),
        'party_ledger_name' => $v['partyLedgerName'] ?? ($v['PartyLedgerName'] ?? null),
        'narration' => $v['narration'] ?? ($v['Narration'] ?? null),
        'total_amount' => (float)($v['totalAmount'] ?? ($v['TotalAmount'] ?? 0)),
    ];
}

function assertEq($expected, $actual, string $msg): void {
    if ($expected !== $actual) {
        fwrite(STDERR, "FAIL: $msg (expected " . var_export($expected, true) . ", got " . var_export($actual, true) . ")\n");
        exit(1);
    }
}

$passed = 0;

// 1. PascalCase payload
$p = mapVoucherFields([
    'Guid' => 'g-1',
    'VoucherNumber' => 'V-001',
    'VoucherType' => 'Payment',
    'VoucherDate' => '2026-12-23T00:00:00',
    'PartyLedgerName' => 'Cash',
    'Narration' => 'Paid',
    'TotalAmount' => 500.5,
    'AlterId' => 25,
]);
assertEq('g-1', $p['tally_guid'], 'PascalCase tally_guid');
assertEq('V-001', $p['voucher_number'], 'PascalCase voucher_number');
assertEq('Payment', $p['voucher_type'], 'PascalCase voucher_type');
assertEq('2026-12-23', $p['voucher_date'], 'PascalCase voucher_date');
assertEq('Cash', $p['party_ledger_name'], 'PascalCase party_ledger_name');
assertEq('Paid', $p['narration'], 'PascalCase narration');
assertEq(500.5, $p['total_amount'], 'PascalCase total_amount');
assertEq(25, $p['alter_id'], 'PascalCase alter_id');
$passed++;

// 2. camelCase payload
$c = mapVoucherFields([
    'guid' => 'g-2',
    'voucherNumber' => 'V-002',
    'voucherType' => 'Receipt',
    'date' => '2026-12-22',
    'partyLedgerName' => 'Bank',
    'narration' => 'Recd',
    'totalAmount' => 100.0,
    'alterId' => 10,
]);
assertEq('g-2', $c['tally_guid'], 'camelCase tally_guid');
assertEq('2026-12-22', $c['voucher_date'], 'camelCase date');
$passed++;

// 3. Empty Guid falls back to VoucherNumber
$f = mapVoucherFields(['Guid' => '', 'VoucherNumber' => 'V-003']);
assertEq('V-003', $f['tally_guid'], 'Fallback to VoucherNumber');
$passed++;

// 4. Both missing -> VALIDATION_ERROR
$m = mapVoucherFields(['Guid' => '', 'VoucherNumber' => '']);
assertEq('VALIDATION_ERROR', $m['error'] ?? null, 'Missing both identifiers');
$passed++;

echo "PASSED: $passed/4 tests\n";
