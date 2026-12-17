-- Удаляем распределения, оставшиеся от уже удалённых строк заказов ERP.
DELETE allocation
FROM `online_order_item_order_item` AS allocation
LEFT JOIN `order_items` AS order_item ON order_item.`id` = allocation.`order_item_id`
WHERE order_item.`id` IS NULL;
