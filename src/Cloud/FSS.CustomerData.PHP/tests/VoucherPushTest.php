<?php
declare(strict_types=1);

$pdo = new PDO('sqlite::memory:');
$pdo->setAttribute(PDO::ATTR_ERRMODE, PDO::ERRMODE_EXCEPTION);
$pdo->exec('CREATE TABLE tally_companies (id INTEGER PRIMARY KEY AUTOINCREMENT, company_guid TEXT UNIQUE, company_name TEXT)');
$pdo->exec('CREATE TABLE vouchers (id INTEGER PRIMARY KEY AUTOINCREMENT, company_id INTEGER, tally_guid TEXT, alter_id INTEGER, voucher_number TEXT, voucher_type TEXT, voucher_date TEXT, party_ledger_name TEXT, narration TEXT, total_amount REAL, source_system TEXT, UNIQUE(company_id, tally_guid))');
$pdo->exec("INSERT INTO tally_companies (company_guid, company_name) VALUES ('c3dd2df8-0d65-4446-891b-f7cb248f13a9', 'Balaji Softwaren Limited')");
$pdo->exec("INSERT INTO vouchers (company_id, tally_guid, alter_id, voucher_number, voucher_type, voucher_date, total_amount, source_system) VALUES (1, 'web-guid-1', 0, 'WEB-VCH-1', 'Payment', '2026-12-31', 100.0, 'tally-web')");

function runPush(PDO $pdo, array $body): array {
    $guid = trim((string)($body['companyGuid'] ?? ''));
    if ($guid === '') return [400, ['error' => 'COMPANY_GUID_REQUIRED']];
    $c = $pdo->prepare('SELECT id FROM tally_companies WHERE company_guid = ?');
    $c->execute([$guid]);
    $cid = $c->fetchColumn();
    if ($cid === false) return [400, ['error' => 'UNKNOWN_COMPANY_GUID']];
    $cid = (int)$cid;
    if (isset($body['companyId']) && (int)$body['companyId'] !== $cid) return [400, ['error' => 'COMPANY_IDENTITY_MISMATCH']];

    $pdo->beginTransaction();
    $ins = 0; $upd = 0;
    $sel = $pdo->prepare('SELECT id, source_system FROM vouchers WHERE company_id = ? AND tally_guid = ?');
    $u = $pdo->prepare('UPDATE vouchers SET voucher_number = ?, total_amount = ?, narration = ?, alter_id = ? WHERE id = ?');
    $i = $pdo->prepare('INSERT INTO vouchers (company_id, tally_guid, alter_id, voucher_number, voucher_type, voucher_date, party_ledger_name, narration, total_amount, source_system) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)');
    foreach ($body['vouchers'] as $v) {
        $entries = $v['ledgerEntries'] ?? [];
        if (count($entries) > 0) {
            $dr = 0.0; $cr = 0.0;
            foreach ($entries as $e) {
                $amt = abs((float)$e['amount']);
                if (!empty($e['isDeemedPositive'])) $dr += $amt; else $cr += $amt;
            }
            if (abs($dr - $cr) > 0.01) { $pdo->rollBack(); return [400, ['error' => 'UNBALANCED_VOUCHER']]; }
        }
        $sel->execute([$cid, $v['guid']]);
        $ex = $sel->fetch(PDO::FETCH_ASSOC);
        if ($ex) {
            if ($ex['source_system'] === 'tally-web') { $pdo->rollBack(); return [409, ['error' => 'VOUCHER_SOURCE_CONFLICT', 'inserted' => 0, 'updated' => 0, 'rejected' => 1]]; }
            $u->execute([$v['voucherNumber'], (float)$v['totalAmount'], $v['narration'] ?? null, (int)($v['alterId'] ?? 0), (int)$ex['id']]);
            $upd++;
        } else {
            $i->execute([$cid, $v['guid'], (int)($v['alterId'] ?? 0), $v['voucherNumber'], $v['voucherType'], $v['voucherDate'], null, $v['narration'] ?? null, (float)$v['totalAmount'], 'TALLY']);
            $ins++;
        }
    }
    $pdo->commit();
    return [200, ['status' => 'OK', 'inserted' => $ins, 'updated' => $upd, 'rejected' => 0]];
}

$g = 'c3dd2df8-0d65-4446-891b-f7cb248f13a9';
assert(runPush($pdo, ['companyGuid' => '', 'vouchers' => []])[0] === 400);
assert(runPush($pdo, ['companyGuid' => 'unknown', 'vouchers' => []])[0] === 400);
assert(runPush($pdo, ['companyGuid' => $g, 'companyId' => 2, 'vouchers' => []])[0] === 400);
[$s1, $r1] = runPush($pdo, ['companyGuid' => $g, 'vouchers' => [['guid' => 't-1', 'voucherNumber' => 'T1', 'voucherType' => 'Payment', 'voucherDate' => '2026-12-31', 'totalAmount' => 50, 'ledgerEntries' => [['amount' => 50, 'isDeemedPositive' => true], ['amount' => 50, 'isDeemedPositive' => false]]]]]);
assert($s1 === 200 && $r1['inserted'] === 1 && $r1['updated'] === 0);
[$s2, $r2] = runPush($pdo, ['companyGuid' => $g, 'vouchers' => [['guid' => 't-1', 'voucherNumber' => 'T1', 'voucherType' => 'Payment', 'voucherDate' => '2026-12-31', 'totalAmount' => 75, 'alterId' => 2]]]);
assert($s2 === 200 && $r2['inserted'] === 0 && $r2['updated'] === 1);
[$s3, $r3] = runPush($pdo, ['companyGuid' => $g, 'vouchers' => [['guid' => 'web-guid-1', 'voucherNumber' => 'WEB-VCH-1', 'voucherType' => 'Payment', 'voucherDate' => '2026-12-31', 'totalAmount' => 999]]]);
assert($s3 === 409 && $r3['error'] === 'VOUCHER_SOURCE_CONFLICT' && $r3['rejected'] === 1);
[$s4, $r4] = runPush($pdo, ['companyGuid' => $g, 'vouchers' => [['guid' => 't-2', 'voucherNumber' => 'T2', 'voucherType' => 'Payment', 'voucherDate' => '2026-12-31', 'totalAmount' => 50, 'ledgerEntries' => [['amount' => 50, 'isDeemedPositive' => true], ['amount' => 10, 'isDeemedPositive' => false]]]]]);
assert($s4 === 400 && $r4['error'] === 'UNBALANCED_VOUCHER');
echo "PHP_VOUCHER_TESTS_PASSED=7\n";
