[out:json][timeout:90];

// Vitosha Nature Park boundary
rel(1407626);
map_to_area->.vitosha;

// Restricted and military areas
(
  wr["landuse"="military"](42.44,23.12,42.68,23.43);
  wr["military"](42.44,23.12,42.68,23.43);
  wr["access"~"^(private|no|military|restricted)$"]["highway"!~".*"](42.44,23.12,42.68,23.43);
);
map_to_area->.restrictedAreas;

// Walkable trail network (park + Chuypetlovo enclave)
(
  way["highway"~"^(path|footway|track|steps|bridleway|pedestrian|unclassified|tertiary|service)$"]
     ["access"!~"^(private|no|military|restricted|permit|customers)$"]
     ["foot"!~"^(no|private|discouraged|use_sidepath)$"]
     ["service"!~"^(driveway|parking_aisle|private|emergency_access)$"]
     ["area"!="yes"]
     (area.vitosha);

  way["highway"~"^(path|footway|track|steps|pedestrian|residential|unclassified|tertiary|service)$"]
     ["access"!~"^(private|no|military|restricted|permit|customers)$"]
     ["foot"!~"^(no|private|discouraged|use_sidepath)$"]
     ["service"!~"^(driveway|parking_aisle|private|emergency_access)$"]
     ["area"!="yes"]
     (42.5095,23.2360,42.5235,23.2555);
)->.allTrails;

way.allTrails(area.restrictedAreas)->.restrictedTrails;
(.allTrails; - .restrictedTrails;)->.trails;

// POIs across the 5 categories (park + Chuypetlovo enclave)
(
  nwr["tourism"~"^(alpine_hut|wilderness_hut)$"](area.vitosha);

  nwr["amenity"="shelter"]["shelter_type"!~"^(public_transport|picnic_shelter|gazebo)$"](area.vitosha);
  nwr["amenity"="shelter"]["shelter_type"!~"^(public_transport|picnic_shelter|gazebo)$"](42.5095,23.2360,42.5235,23.2555);

  node["natural"="peak"](area.vitosha);

  node["amenity"="drinking_water"](area.vitosha);
  node["amenity"="drinking_water"](42.5095,23.2360,42.5235,23.2555);
  node["natural"="spring"](area.vitosha);
  node["natural"="spring"](42.5095,23.2360,42.5235,23.2555);

  nwr["tourism"="viewpoint"](area.vitosha);
  nwr["tourism"="viewpoint"](42.5095,23.2360,42.5235,23.2555);
  nwr["waterway"="waterfall"](area.vitosha);
  nwr["natural"="scree"]["name"](area.vitosha);
  nwr["natural"~"^(rock|water)$"]["name"](area.vitosha);
  nwr["landuse"="meadow"]["name"](area.vitosha);
  nwr["natural"="grassland"]["name"](area.vitosha);
  nwr["tourism"="picnic_site"]["name"](area.vitosha);
  nwr["tourism"="attraction"]["name"](area.vitosha);
  nwr["tourism"="museum"]["name"](area.vitosha);
  nwr["amenity"~"^(place_of_worship|monastery)$"]["name"](area.vitosha);
  nwr["amenity"~"^(place_of_worship|monastery)$"]["name"](42.5095,23.2360,42.5235,23.2555);
  nwr["place"="locality"]["name"](area.vitosha);
  node["place"="village"]["name"="Чуйпетлово"](42.5095,23.2360,42.5235,23.2555);
)->.allPois;

nwr.allPois
  ["access"!~"^(private|no|customers|members|restricted|military)$"]
  ["disused"!="yes"]
  ["abandoned"!="yes"]
  ["ruins"!="yes"]
  ["building"!="ruins"]
  ["operational_status"!="closed"]->.openPois;

nwr.openPois(area.restrictedAreas)->.restrictedPois;
(.openPois; - .restrictedPois;)->.pois;

// Output trails as ways and polygon POIs as center points
node.pois->.poiNodes;
way.pois->.poiWays;
rel.pois->.poiRels;

.trails out body;
.poiNodes out body;
.poiWays out tags center;
.poiRels out tags center;
node(w.trails)->.trailNodes;
(.trailNodes; - .poiNodes;);
out skel qt;