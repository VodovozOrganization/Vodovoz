-- Идентификатор строки заказа в Mindbox.
ALTER TABLE `order_items`
    ADD COLUMN `mindbox_line_id` VARCHAR(64) NULL AFTER `bonuses_written_off`;
