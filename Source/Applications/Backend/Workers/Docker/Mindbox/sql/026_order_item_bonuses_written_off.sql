-- Бонусы Mindbox, списанные на строку заказа ERP.
ALTER TABLE `order_items`
    ADD COLUMN `bonuses_written_off` INT(10) UNSIGNED NOT NULL DEFAULT 0 AFTER `price`;
