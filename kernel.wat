(module
  (memory (export "memory") 1)
  ;; Input at offset 0, output at 16384. Argument is byte length.
  (func (export "transform") (param $bytes i32)
    (local $i i32)
    (block $end
      (loop $next
        (br_if $end (i32.ge_u (local.get $i) (local.get $bytes)))
        (f64.store offset=16384 (local.get $i)
          (f64.add
            (f64.mul (f64.load (local.get $i)) (f64.const 1.5))
            (f64.const 0.25)))
        (local.set $i (i32.add (local.get $i) (i32.const 8)))
        (br $next)))))
