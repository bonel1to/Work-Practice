param([string]$Url='http://127.0.0.1:5140')
# Только для отдельной тестовой базы. Тест создаёт заказы и отменяет их.
$ErrorActionPreference='Stop'
if ($Url -notmatch '^http://127\.0\.0\.1:\d+$') {throw 'Нужен локальный адрес'}
$sku='TG-2001'
function Get-Stock { (Invoke-RestMethod "$Url/api/client/catalog/$sku").stock }
function New-Basket([int]$count) {
    $client=[Net.Http.HttpClient]::new()
    $body=[Net.Http.StringContent]::new((@{qty=$count}|ConvertTo-Json),[Text.Encoding]::UTF8,'application/json')
    $response=$client.PutAsync("$Url/api/client/cart/$sku",$body).Result
    if(!$response.IsSuccessStatusCode){throw 'Не удалось создать корзину'}
    return $client
}
$initial=Get-Stock
if($initial -lt 1){throw 'Импортируйте книгу в чистую тестовую БД'}
$ids=@()
try {
    if($initial -gt 1){
        $prep=New-Basket ($initial-1)
        $order=$prep.PostAsync("$Url/api/client/orders",$null).Result
        if(!$order.IsSuccessStatusCode){throw 'Подготовка не удалась'}
        $ids+=($order.Content.ReadAsStringAsync().Result|ConvertFrom-Json).id
    }
    if((Get-Stock) -ne 1){throw 'Должна остаться одна штука'}
    $first=New-Basket 1
    $second=New-Basket 1
    $one=$first.PostAsync("$Url/api/client/orders",$null)
    $two=$second.PostAsync("$Url/api/client/orders",$null)
    $codes=foreach($task in $one,$two){
        if($task.Result.IsSuccessStatusCode){$ids+=($task.Result.Content.ReadAsStringAsync().Result|ConvertFrom-Json).id}
        [int]$task.Result.StatusCode
    }
    $left=Get-Stock
    "HTTP $codes | Остаток $left"
    if((($codes|Sort-Object) -join ',') -ne '200,409' -or $left -ne 0){throw 'Ошибка параллельного заказа'}
} finally {
    foreach($id in $ids){
        Invoke-RestMethod "$Url/api/admin/orders/$id" -Method Put -ContentType application/json -Body '{"state":"Cancelled"}'
    }
}
if((Get-Stock) -ne $initial){throw 'Не восстановлен остаток'}
"Остаток восстановлен до $initial"

