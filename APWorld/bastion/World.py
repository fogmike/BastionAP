import logging
from typing import Any
import json
import hashlib, pkgutil

from worlds.AutoWorld import World

from . import Items, Locations, Regions, Rules
from . import Options as Bastion_Options

class BastionWorld(World):
    
    game = "Bastion"
    
    options_dataclass = Bastion_Options.BastionOptions
    options: Bastion_Options.BastionOptions
    
    location_name_to_id = Locations.LOCATION_NAME_TO_ID
    item_name_to_id = Items.ITEM_NAME_TO_ID
    
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    origin_region_name = apdata["origin_region"]
    
    logger = logging.getLogger("Bastion")
    
    item_name_groups = Items.ITEM_GROUPS
    location_name_groups = Locations.LOCATION_GROUPS
     
    def create_regions(self) -> None:
        Regions.create_and_connect_regions(self)
        Locations.create_all_locations(self)
    
    def set_rules(self) -> None:
        Rules.set_all_rules(self)
        
    def create_items(self) -> None:
        Items.create_all_items(self)
        
    def create_item(self, name: str) -> Items.BastionItem:
        return Items.create_item_with_correct_classification(self, name)

    def get_filler_item_name(self) -> str:
        return Items.get_random_filler_item_name(self)
    
    def fill_slot_data(self) -> dict[str, Any]:
        output = {}
        output["apworld_version"] = self.world_version.as_simple_string()
        raw = pkgutil.get_data(__name__, "apdata.json")
        output["apdata_hash"] = hashlib.sha256(raw.removeprefix(b"\xef\xbb\xbf").replace(b"\r", b"")).hexdigest()
        return output