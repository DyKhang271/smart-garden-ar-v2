# Dữ liệu sau dedup toàn cục, trước chia tập

Raw=18906; giữ=10246; bỏ=8660; ảnh lỗi=0. Seed42, pHash≤4, cùng leaf_id gộp; xung đột nhãn loại cả nhóm.

|Nhãn|pv_train|pv_val|pv_test|plantdoc_train|plantdoc_test|field|
|---|---|---|---|---|---|---|
|tomato_bacterial_spot|369|79|79|97|8|0|
|tomato_early_blight|176|38|37|72|9|0|
|tomato_late_blight|847|181|182|96|10|0|
|tomato_leaf_mold|165|36|35|84|6|0|
|tomato_septoria_leaf_spot|714|153|153|129|11|0|
|tomato_spider_mites|288|62|61|2|0|0|
|tomato_target_spot|982|210|211|0|0|0|
|tomato_yellow_leaf_curl_virus|2292|491|492|66|6|0|
|tomato_mosaic_virus|260|56|56|43|10|0|
|tomato_healthy|580|124|125|55|8|0|

PlantDoc giữ membership train/test gốc sau loại trùng; target_spot không có trong PlantDoc. Lớp không có support bị loại khỏi macro-F1 PlantDoc, nhưng dự đoán nhầm sang lớp đó vẫn bị tính sai.
