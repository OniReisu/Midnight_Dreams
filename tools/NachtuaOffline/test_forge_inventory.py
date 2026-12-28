import unittest
from WatchForgeArmy import quantities, daily_note

class Inventory(unittest.TestCase):
    def test_inventory_is_not_bank(self):
        result=quantities([{"name":"Void Aura","quantity":695},{"name":"Not used","quantity":999}])
        self.assertEqual(result,{"Void Aura":695})
    def test_daily(self):
        self.assertIn("11/13",daily_note({"Dage's Scroll Fragment":11},"missing Valiance"))
        self.assertEqual(daily_note({"Dage's Scroll Fragment":11,"Drakath Armor":1},"missing Valiance"),"")
        self.assertEqual(daily_note({},"missing Valiance"),"")
        self.assertEqual(daily_note({"Dage's Scroll Fragment":11},"Ultra ready"),"")
if __name__=="__main__":unittest.main()
