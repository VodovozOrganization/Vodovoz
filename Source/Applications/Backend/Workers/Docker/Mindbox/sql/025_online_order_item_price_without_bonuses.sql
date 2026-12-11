-- Цена позиции с учетом всех скидок ERP, но без списания бонусов.
-- Нужна для передачи basePricePerItem в Mindbox без обратного расчета из current_sum + bonuses_written_off.
ALTER TABLE `online_order_items`
    ADD COLUMN `price_without_bonuses` DECIMAL(10, 2) NULL AFTER `bonuses_written_off`;
