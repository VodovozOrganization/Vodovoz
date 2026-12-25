-- Соответствие строк online-заказа строкам заказа ERP и распределение количества/бонусов.
CREATE TABLE IF NOT EXISTS `online_order_item_order_item` (
    `id` INT(10) UNSIGNED NOT NULL AUTO_INCREMENT,
    `online_order_item_id` INT(10) UNSIGNED NOT NULL,
    `order_item_id` INT(10) UNSIGNED NOT NULL,
    `mindbox_line_id` VARCHAR(64) NULL,
    `quantity` DECIMAL(10, 3) NOT NULL DEFAULT 0,
    `bonuses_written_off` INT(10) UNSIGNED NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `ix_online_order_item_order_item_online_item` (`online_order_item_id`),
    KEY `ix_online_order_item_order_item_order_item` (`order_item_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
