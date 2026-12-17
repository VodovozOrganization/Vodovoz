-- Приведение новых целочисленных колонок к принятому в БД типу INT(10) UNSIGNED.
ALTER TABLE `order_items`
    MODIFY COLUMN `bonuses_written_off` INT(10) UNSIGNED NOT NULL DEFAULT 0;

ALTER TABLE `online_order_items`
    MODIFY COLUMN `bonuses_written_off` INT(10) UNSIGNED NOT NULL DEFAULT 0;

ALTER TABLE `online_order_item_order_item`
    MODIFY COLUMN `id` INT(10) UNSIGNED NOT NULL AUTO_INCREMENT,
    MODIFY COLUMN `online_order_item_id` INT(10) UNSIGNED NOT NULL,
    MODIFY COLUMN `order_item_id` INT(10) UNSIGNED NOT NULL,
    MODIFY COLUMN `bonuses_written_off` INT(10) UNSIGNED NOT NULL DEFAULT 0;
