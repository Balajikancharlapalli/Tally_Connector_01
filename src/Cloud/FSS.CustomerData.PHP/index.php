<?php
declare(strict_types=1);
ini_set('display_errors', '0');

header('Content-Type: application/json; charset=utf-8');

function json_out(int $code, array $data): never {
    http_response_code($code);
    echo json_encode($data, JSON_UNESCAPED_SLASHES);
    exit;
}

$expectedKey = getenv('CUSTOMER_API_KEY') ?: '';
$allowedTenant = getenv('ALLOWED_TENANT_ID') ?: '';
$allowedCompany = getenv('ALLOWED_COMPANY_ID') ?: '';

$providedKey = trim($_SERVER['HTTP_X_API_KEY'] ?? '');
if ($providedKey === '' && isset($_SERVER['HTTP_AUTHORIZATION']) && str_starts_with($_SERVER['HTTP_AUTHORIZATION'], 'Bearer ')) {
    $providedKey = trim(substr($_SERVER['HTTP_AUTHORIZATION'], 7));
}
if ($expectedKey === '' || !hash_equals($expectedKey, $providedKey)) {
    json_out(401, ['error' => 'UNAUTHORIZED', 'message' => 'Invalid or missing Customer API key.']);
}

$tenantId = trim($_SERVER['HTTP_X_TENANT_ID'] ?? '');
if ($allowedTenant !== '' && $tenantId !== '' && !hash_equals($allowedTenant, $tenantId)) {
    json_out(403, ['error' => 'FORBIDDEN_TENANT', 'message' => 'Tenant identifier is not authorized.']);
}
$companyHeader = trim($_SERVER['HTTP_X_COMPANY_ID'] ?? '');
if ($allowedCompany !== '' && $companyHeader !== '' && !hash_equals($allowedCompany, $companyHeader)) {
    json_out(403, ['error' => 'FORBIDDEN_COMPANY', 'message' => 'Company identifier is not authorized.']);
}

try {
    $dsn = sprintf('mysql:host=%s;port=%s;dbname=%s;charset=utf8mb4', getenv('DB_HOST') ?: '127.0.0.1', getenv('DB_PORT') ?: '3306', getenv('DB_NAME') ?: '');
    $pdo = new PDO($dsn, getenv('DB_USER') ?: '', getenv('DB_PASSWORD') ?: '', [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
    ]);
} catch (Throwable) {
    json_out(503, ['error' => 'CUSTOMER_DB_UNAVAILABLE', 'message' => 'Database connection failed.']);
}

$method = $_SERVER['REQUEST_METHOD'] ?? 'GET';
$path = parse_url($_SERVER['REQUEST_URI'] ?? '/', PHP_URL_PATH) ?: '/';
$body = json_decode(file_get_contents('php://input') ?: '{}', true) ?: [];

if ($method === 'GET' && $path === '/health') {
    $pdo->query('SELECT 1');
    json_out(200, ['status' => 'healthy', 'database' => 'connected', 'version' => '1.0.0']);
}
if ($method === 'GET' && $path === '/v1/sync/status') {
    json_out(200, ['status' => 'IDLE', 'version' => '1.0.0']);
}
function resolveCanonicalCompanyId(PDO $pdo, array $body): int {
    $companyGuid = trim((string)($body['companyGuid'] ?? ''));
    if ($companyGuid === '') {
        json_out(400, ['error' => 'COMPANY_GUID_REQUIRED']);
    }
    $cStmt = $pdo->prepare('SELECT id FROM tally_companies WHERE company_guid = ? LIMIT 1');
    $cStmt->execute([$companyGuid]);
    $resolvedId = $cStmt->fetchColumn();
    if ($resolvedId === false) {
        json_out(400, ['error' => 'UNKNOWN_COMPANY_GUID']);
    }
    $companyId = (int)$resolvedId;
    $headerCompanyId = $_SERVER['HTTP_X_COMPANY_ID'] ?? null;
    $suppliedId = $body['companyId'] ?? $headerCompanyId;
    if ($suppliedId !== null && $suppliedId !== '' && (int)$suppliedId !== $companyId) {
        json_out(400, ['error' => 'COMPANY_IDENTITY_MISMATCH']);
    }
    return $companyId;
}

if ($method === 'POST' && $path === '/v1/sync/push/masters') {
    $companyName = $body['companyName'] ?? '';
    $ledgers = $body['bundle']['ledgers'] ?? ($body['ledgers'] ?? []);
    if ($companyName === '') json_out(400, ['error' => 'VALIDATION_ERROR']);
    $companyId = resolveCanonicalCompanyId($pdo, $body);
    $pdo->beginTransaction();
    try {
        $count = 0;
        foreach ($ledgers as $l) {
            $uStmt = $pdo->prepare('INSERT INTO ledgers (company_id, tally_guid, name, parent_group, opening_balance, alter_id, source_system) VALUES (?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE name = VALUES(name), parent_group = VALUES(parent_group), opening_balance = VALUES(opening_balance), alter_id = VALUES(alter_id)');
            $uStmt->execute([$companyId, $l['guid'] ?? $l['name'], $l['name'], $l['parentGroup'] ?? ($l['parent'] ?? 'Sundry Debtors'), (float)($l['openingBalance'] ?? 0), (int)($l['alterId'] ?? 0), 'TALLY']);
            $count++;
        }
        $pdo->commit();
        json_out(200, ['status' => 'OK', 'persisted' => $count]);
    } catch (Throwable $e) {
        error_log(sprintf('[POST /v1/sync/push/vouchers] %s (%s): %s', get_class($e), (string)$e->getCode(), $e->getMessage()));
        try {
            if ($pdo->inTransaction()) {
                $pdo->rollBack();
            }
        } catch (Throwable $rb) {
            error_log(sprintf('[POST /v1/sync/push/vouchers] rollback failed (%s): %s', get_class($rb), $rb->getMessage()));
        }
        json_out(503, ['error' => 'CUSTOMER_DB_UNAVAILABLE']);
    }
}
if ($method === 'POST' && $path === '/v1/sync/push/vouchers') {
    $companyName = $body['companyName'] ?? '';
    $vouchers = $body['vouchers'] ?? [];
    if ($companyName === '' || !is_array($vouchers)) json_out(400, ['error' => 'VALIDATION_ERROR']);
    $companyId = resolveCanonicalCompanyId($pdo, $body);
    $pdo->beginTransaction();
    try {
        $inserted = 0;
        $updated = 0;
        $selStmt = $pdo->prepare('SELECT id, source_system FROM vouchers WHERE company_id = ? AND tally_guid = ? FOR UPDATE');
        $updStmt = $pdo->prepare('UPDATE vouchers SET voucher_number = ?, total_amount = ?, narration = ?, alter_id = ? WHERE id = ?');
        $insStmt = $pdo->prepare('INSERT INTO vouchers (company_id, tally_guid, alter_id, voucher_number, voucher_type, voucher_date, party_ledger_name, narration, total_amount, source_system) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)');
        foreach ($vouchers as $v) {
            $entries = $v['ledgerEntries'] ?? ($v['entries'] ?? []);
            if (count($entries) > 0) {
                $dr = 0.0; $cr = 0.0;
                foreach ($entries as $e) {
                    $amt = abs((float)($e['amount'] ?? ($e['Amount'] ?? 0)));
                    $deemed = $e['isDeemedPositive'] ?? ($e['IsDeemedPositive'] ?? false);
                    if (!empty($deemed)) $dr += $amt; else $cr += $amt;
                }
                if (abs($dr - $cr) > 0.01) {
                    $pdo->rollBack();
                    json_out(400, ['error' => 'UNBALANCED_VOUCHER']);
                }
            }
            $vNumber = trim((string)($v['voucherNumber'] ?? ($v['VoucherNumber'] ?? '')));
            $vGuidRaw = $v['guid'] ?? ($v['Guid'] ?? null);
            $vGuid = trim((string)($vGuidRaw !== null && $vGuidRaw !== '' ? $vGuidRaw : $vNumber));
            if ($vGuid === '') {
                $pdo->rollBack();
                json_out(400, ['error' => 'VALIDATION_ERROR', 'message' => 'Voucher guid or voucherNumber is required.']);
            }
            $vType = $v['voucherType'] ?? ($v['VoucherType'] ?? 'Sales');
            $vDate = substr((string)($v['voucherDate'] ?? ($v['VoucherDate'] ?? ($v['date'] ?? ($v['Date'] ?? '')))), 0, 10);
            $vParty = $v['partyLedgerName'] ?? ($v['PartyLedgerName'] ?? null);
            $vNarration = $v['narration'] ?? ($v['Narration'] ?? null);
            $vTotal = (float)($v['totalAmount'] ?? ($v['TotalAmount'] ?? 0));
            $vAlterId = (int)($v['alterId'] ?? ($v['AlterId'] ?? 0));

            $selStmt->execute([$companyId, $vGuid]);
            $existing = $selStmt->fetch(PDO::FETCH_ASSOC);
            if ($existing) {
                if ($existing['source_system'] === 'tally-web') {
                    $pdo->rollBack();
                    json_out(409, ['error' => 'VOUCHER_SOURCE_CONFLICT', 'inserted' => 0, 'updated' => 0, 'rejected' => 1]);
                }
                $updStmt->execute([$vNumber, $vTotal, $vNarration, $vAlterId, (int)$existing['id']]);
                $updated++;
            } else {
                $insStmt->execute([$companyId, $vGuid, $vAlterId, $vNumber, $vType, $vDate, $vParty, $vNarration, $vTotal, 'TALLY']);
                $inserted++;
            }
        }
        $pdo->commit();
        json_out(200, ['status' => 'OK', 'persisted' => $inserted + $updated, 'inserted' => $inserted, 'updated' => $updated, 'rejected' => 0]);
    } catch (Throwable $e) {
        error_log(sprintf('[POST /v1/sync/push/vouchers] %s (%s): %s', get_class($e), (string)$e->getCode(), $e->getMessage()));
        try {
            if ($pdo->inTransaction()) {
                $pdo->rollBack();
            }
        } catch (Throwable $rb) {
            error_log(sprintf('[POST /v1/sync/push/vouchers] rollback failed (%s): %s', get_class($rb), $rb->getMessage()));
        }
        json_out(503, ['error' => 'CUSTOMER_DB_UNAVAILABLE']);
    }
}
if ($method === 'POST' && $path === '/v1/sync/push/reports') {
    if (empty($body['companyName'])) json_out(400, ['error' => 'VALIDATION_ERROR']);
    json_out(200, ['status' => 'OK']);
}
if ($method === 'GET' && ($path === '/v1/sync/pull/masters' || $path === '/v1/sync/pull/vouchers')) {
    $type = $path === '/v1/sync/pull/masters' ? 'MASTER' : 'VOUCHER';
    $qStmt = $pdo->prepare("SELECT id, company_id, integration_id, record_type, payload_json FROM export_queue WHERE record_type = ? AND status = 'PENDING' ORDER BY id ASC LIMIT 50");
    $qStmt->execute([$type]);
    $items = $qStmt->fetchAll();
    foreach ($items as &$item) {
        $payload = json_decode((string)$item['payload_json'], true) ?: [];
        if ($type === 'VOUCHER' && empty($payload['ledgerEntries']) && !empty($payload['voucherNumber'])) {
            $vStmt = $pdo->prepare('SELECT id, narration FROM vouchers WHERE company_id = ? AND voucher_number = ? LIMIT 1');
            $vStmt->execute([(int)$item['company_id'], $payload['voucherNumber']]);
            $vRow = $vStmt->fetch();
            if ($vRow) {
                if (empty($payload['narration']) && !empty($vRow['narration'])) {
                    $payload['narration'] = $vRow['narration'];
                }
                $eStmt = $pdo->prepare('SELECT ledger_name, is_deemed_positive, amount, cost_centre_name FROM voucher_entries WHERE voucher_id = ? ORDER BY id ASC');
                $eStmt->execute([(int)$vRow['id']]);
                $entries = [];
                foreach ($eStmt->fetchAll() as $er) {
                    $entries[] = [
                        'ledgerName' => $er['ledger_name'],
                        'isDeemedPositive' => (bool)$er['is_deemed_positive'],
                        'amount' => (float)$er['amount'],
                        'costCentreName' => $er['cost_centre_name']
                    ];
                }
                if (count($entries) > 0) {
                    $payload['ledgerEntries'] = $entries;
                }
            }
        }
        $item['payload'] = $payload;
        unset($item['payload_json']);
    }
    json_out(200, ['items' => $items]);
}
if ($method === 'POST' && $path === '/v1/sync/acknowledge') {
    $ids = $body['ids'] ?? ($body['queueIds'] ?? []);
    $status = $body['status'] ?? 'EXPORTED';
    if (!is_array($ids) || count($ids) === 0) json_out(400, ['error' => 'VALIDATION_ERROR']);
    $placeholders = implode(',', array_fill(0, count($ids), '?'));
    $aStmt = $pdo->prepare("UPDATE export_queue SET status = ? WHERE id IN ($placeholders)");
    $aStmt->execute(array_merge([$status], array_map('intval', $ids)));
    json_out(200, ['acknowledged' => $aStmt->rowCount(), 'status' => $status]);
}
if ($method === 'POST' && $path === '/v1/sync/failures') {
    if (empty($body['errorMessage'])) json_out(400, ['error' => 'VALIDATION_ERROR']);
    try {
        $fStmt = $pdo->prepare('INSERT INTO error_logs (company_id, error_code, source_module, message, details_json) VALUES (?, ?, ?, ?, ?)');
        $fStmt->execute([$body['companyId'] ?? null, $body['errorCode'] ?? 'SYNC_FAILURE', 'DESKTOP_SYNC', $body['errorMessage'], json_encode(['recordType' => $body['recordType'] ?? null, 'sourceRecordId' => $body['sourceRecordId'] ?? null])]);
        json_out(200, ['status' => 'LOGGED']);
    } catch (Throwable) {
        json_out(503, ['error' => 'CUSTOMER_DB_UNAVAILABLE']);
    }
}

json_out(404, ['error' => 'NOT_FOUND']);
